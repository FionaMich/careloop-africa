"""Load a Synthea population into the local OpenMRS 3, so the worklist, the messages and the dashboards run on
thousands of patients whose clinical timelines come from a real generator, not from a hand-written list.

Synthea (https://github.com/synthetichealth/synthea) simulates whole lives with published disease models: blood
pressure rises with age and treatment, diabetes is diagnosed from glucose, HIV care produces viral loads. Its people
are Americans, so this loader keeps every date and value Synthea generated and replaces only the name, the town and
the phone with ones from the market (MARKET=ke|za|ng). Every record stays synthetic; nothing here is a real person.

What crosses into OpenMRS, per patient: sex, birth date, a local name and town, and, from the last DAYS days, the
observations the loop rules read (LOINC to CIEL below). HIV care patients get a return-visit date 30 days after their
last visit, the Kenyan refill interval (R-05): when that date has passed, the missed-visit rule opens a loop.

Reads Synthea's CSV export (patients, observations, conditions), which is a fraction of the size of its FHIR export.
Idempotent: a state file maps each Synthea id to its OpenMRS uuid, so a second run adds only what is new.
Standard library only, like seed.py. Usage: make seed-synthea MARKET=ke POPULATION=2000
"""
import csv, hashlib, json, os, signal, sys, threading, time
from urllib.parse import quote
from concurrent.futures import ThreadPoolExecutor
from datetime import datetime, timedelta

import seed
from seed import COMMUNITY, INTEGRATION, MESSAGING, NOW, OPENMRS, call, concept, first

SOURCE = os.environ.get("SYNTHEA_DIR", "synthea/csv")
MARKET = os.environ.get("MARKET", "ke")
DAYS = int(os.environ.get("DAYS", "365"))
LIMIT = int(os.environ.get("LIMIT", "0")) or None
WORKERS = int(os.environ.get("WORKERS", "4"))
STATE = os.environ.get("STATE_FILE", f"synthea/state-{MARKET}.json")

# LOINC code from Synthea -> CIEL concept the loop rules read. Glucose stays in mg/dL, as CIEL 887 is.
LOINC_TO_CIEL = {"8480-6": 5085, "8462-4": 5086, "2339-0": 887, "2345-7": 887, "20447-9": 856, "25836-8": 856}
HIV = {"86406008", "165816005", "62479008"}  # SNOMED: HIV infection, HIV positive, AIDS

NAMES = {
    "ke": dict(F="Wanjiru Akinyi Achieng Njeri Wambui Atieno Chebet Nyambura Moraa Kerubo Mwende Nafula Wairimu Adhiambo Jepkosgei Kawira Makena Nekesa Auma Waceke",
               M="Kamau Otieno Mutua Kiprop Odhiambo Njoroge Kipchoge Ochieng Mwangi Wafula Kibet Onyango Kariuki Barasa Omondi Cheruiyot Maina Juma Kiptoo Gitau",
               family="Kamau Otieno Mwangi Ochieng Wanjiku Kiprotich Odhiambo Njoroge Mutua Wafula Chebet Onyango Kariuki Barasa Omondi Cheruiyot Maina Akinyi Nyaga Korir Owino Macharia Rotich Muthoni",
               towns="Nairobi Kisumu Nyeri Mombasa Nakuru Eldoret Kakamega Machakos Kisii Thika Meru Homa-Bay Embu Bungoma", country="Kenya", phone="+2547001", langs="sw sw sw en en"),
    "za": dict(F="Thandiwe Nomsa Lerato Zanele Nokuthula Palesa Ayanda Busisiwe Naledi Sibongile Lindiwe Refilwe Nandi Mpho Precious Andiswa Dineo Karabo Thembeka Zodwa",
               M="Sipho Thabo Mandla Bongani Kagiso Sibusiso Themba Lwazi Tshepo Musa Lethabo Neo Siyabonga Vusi Johan Katlego Xolani Andile Mthunzi Pieter",
               family="Dlamini Nkosi Ndlovu Khumalo Mokoena Mahlangu Zulu Mthembu Botha Sithole Mabaso Ngcobo Molefe Radebe Mkhize Shabalala Naidoo Van-der-Merwe Mbatha Cele",
               towns="Soweto Durban Pietermaritzburg Polokwane Mthatha Bloemfontein Gqeberha Tembisa Umlazi Rustenburg Mbombela Khayelitsha", country="South Africa", phone="+277001", langs="zu zu en xh af st"),
    "ng": dict(F="Funmilayo Ngozi Aisha Chiamaka Folake Hauwa Adaeze Yetunde Zainab Ifeoma Bisi Amina Nkechi Titilayo Halima Chinwe Omolara Fatima Uche Kemi",
               M="Chinedu Emeka Musa Oluwaseun Ibrahim Tunde Obinna Abubakar Segun Ikenna Yusuf Babatunde Chukwuma Sani Femi Nnamdi Kayode Aliyu Uchenna Gbenga",
               family="Adeyemi Okafor Bello Okonkwo Ogunleye Abdullahi Eze Balogun Nwosu Mohammed Adebayo Chukwu Usman Afolabi Obi Suleiman Olawale Nwachukwu Garba Akinwale",
               towns="Ibadan Lagos Kano Enugu Abuja Kaduna Port-Harcourt Abeokuta Jos Onitsha Ilorin Owerri Sokoto Benin-City", country="Nigeria", phone="+2347001", langs="en en yo ha ig pcm"),
}

lock = threading.Lock()


def send(method, url, body=None, auth=True):
    """seed.call with retries: a busy OpenMRS answers slowly or with a starting page (503 here); a 4xx is not retried."""
    for attempt in range(5):
        status, out = call(method, url, body, auth=auth)
        if status not in (500, 502, 503, 504):
            return status, out
        time.sleep(3 * (attempt + 1))
    return status, out


def pick(seq, key):
    """A deterministic choice: the same Synthea patient always gets the same name, town and language."""
    items = seq.split()
    return items[int(hashlib.sha256(key.encode()).hexdigest(), 16) % len(items)]


def identifier(source):
    status, body = send("POST", f"{OPENMRS}/ws/rest/v1/idgen/identifiersource/{source}/identifier", {})
    if status not in (200, 201):
        raise RuntimeError(f"identifier {status}")
    return body["identifier"]


def create_patient(body, openmrs=None):
    """The new patient's uuid. A POST that timed out may still have saved the patient, and its retry is then refused
    because the identifier is taken (issue #11), so a refusal is checked against the identifier just sent."""
    base = openmrs or OPENMRS
    status, created = send("POST", f"{base}/ws/rest/v1/patient", body)
    if status in (200, 201):
        return created["uuid"]
    found_status, found = send("GET", f"{base}/ws/rest/v1/patient?identifier={quote(body['identifiers'][0]['identifier'])}")
    results = found.get("results", []) if found_status == 200 and isinstance(found, dict) else []
    if len(results) == 1:
        return results[0]["uuid"]
    try:  # an error body comes back as text, cut at 400 characters
        reason = json.loads(created)["error"]["message"]
    except (ValueError, TypeError, KeyError):
        reason = str(created)
    raise RuntimeError(f"patient {status}: {reason[:120]}")


def local_person(pat, index):
    n, sid = NAMES[MARKET], pat["id"]
    sex = pat["gender"]
    town = pick(n["towns"], sid + "town")
    return dict(given=pick(n[sex], sid + "given"), family=pick(n["family"], sid + "family"), gender=sex, birthdate=pat["birthDate"],
                city=town, country=n["country"], phone=f"{n['phone']}{index:05d}", lang=pick(n["langs"], sid + "lang"),
                chp=f"chp-{town.lower()}-{int(hashlib.sha256(sid.encode()).hexdigest(), 16) % 3 + 1:02d}")


# Synthea's CSV columns (its CSV data dictionary). In append mode Synthea writes no header row, so a file that does not
# start with its own first column name is read with these.
COLUMNS = {
    "patients.csv": "Id,BIRTHDATE,DEATHDATE,SSN,DRIVERS,PASSPORT,PREFIX,FIRST,MIDDLE,LAST,SUFFIX,MAIDEN,MARITAL,RACE,ETHNICITY,GENDER,BIRTHPLACE,ADDRESS,CITY,STATE,COUNTY,FIPS,ZIP,LAT,LON,HEALTHCARE_EXPENSES,HEALTHCARE_COVERAGE,INCOME",
    "observations.csv": "DATE,PATIENT,ENCOUNTER,CATEGORY,CODE,DESCRIPTION,VALUE,UNITS,TYPE",
    "conditions.csv": "START,STOP,PATIENT,ENCOUNTER,SYSTEM,CODE,DESCRIPTION",
}


def table(name, source=None):
    columns = COLUMNS[name].split(",")
    f = open(os.path.join(source or SOURCE, name), newline="")
    headed = f.readline().startswith(columns[0] + ",")
    f.seek(0)
    return csv.DictReader(f) if headed else csv.DictReader(f, fieldnames=columns)


def read_population(concepts):
    """Patients alive today, each with their observations from the last DAYS days grouped by visit time, and HIV status."""
    since = (NOW - timedelta(days=DAYS)).replace(tzinfo=None)
    people = {r["Id"]: {"id": r["Id"], "gender": r["GENDER"], "birthDate": r["BIRTHDATE"], "visits": {}, "hiv": False}
              for r in table("patients.csv") if not r["DEATHDATE"]}
    for r in table("observations.csv"):
        ciel = concepts.get(LOINC_TO_CIEL.get(r["CODE"]))
        person = people.get(r["PATIENT"])
        if not ciel or person is None or r["TYPE"] != "numeric":
            continue
        when = datetime.fromisoformat(r["DATE"].replace("Z", "+00:00")).replace(tzinfo=None)
        if when >= since:
            person["visits"].setdefault(when, {})[ciel] = round(float(r["VALUE"]))  # CIEL 887 refuses decimals (issue #12)
    for r in table("conditions.csv"):
        if r["CODE"] in HIV and r["PATIENT"] in people:
            people[r["PATIENT"]]["hiv"] = True
    return [p for _, p in sorted(people.items()) if p["visits"]]


def load(pat, index, ids, state):
    visits, hiv = pat["visits"], pat["hiv"]
    if pat["id"] in state:
        return "skipped"
    p = local_person(pat, index)
    try:
        ident = identifier(ids["id_source"])
    except RuntimeError as e:
        return str(e)
    body = {"person": {"names": [{"givenName": p["given"], "familyName": p["family"]}], "gender": p["gender"], "birthdate": p["birthdate"],
                       "addresses": [{"cityVillage": p["city"], "country": p["country"]}]},
            "identifiers": [{"identifier": ident, "identifierType": ids["id_type"], "location": ids["location"], "preferred": True}]}
    try:
        ref = create_patient(body)
    except RuntimeError as e:
        return str(e)
    with lock:
        state[pat["id"]] = ref  # kept from here on, so a rerun repairs this patient instead of creating a second one
    refused = post_encounters(pat, ref, ids)
    adult = (NOW.date().year - int(p["birthdate"][:4])) >= 18
    if adult and index % 7:  # about one adult in seven has no phone on record, as in a real register
        send("PUT", f"{MESSAGING}/v1/consents/{ref}", {"phone": p["phone"], "language": p["lang"], "disclosureRecorded": True, "birthYear": int(p["birthdate"][:4])}, auth=False)
    send("PUT", f"{COMMUNITY}/v1/patients/{ref}/chp", {"chpRef": p["chp"]}, auth=False)
    return refused or "loaded"


def stamp(when):
    return when.strftime("%Y-%m-%dT%H:%M:%S.000+0000")


def post_encounters(pat, ref, ids, already=frozenset()):
    """One Vitals encounter per visit time not in `already`; None, or why OpenMRS refused a visit."""
    times = sorted(pat["visits"])
    for when in times:
        if stamp(when) in already:
            continue
        obs = [{"concept": c, "value": v} for c, v in pat["visits"][when].items()]
        if pat["hiv"] and when == times[-1] and ids["return_visit"]:
            obs.append({"concept": ids["return_visit"], "value": (when + timedelta(days=30)).date().isoformat()})
        # shortcut: an encounter POST that timed out after OpenMRS saved it is sent again; with read-sync indexing a write
        # takes well under the 60 s timeout. Look the encounter up by patient and time first if timeouts come back.
        status, _ = send("POST", f"{OPENMRS}/ws/rest/v1/encounter", {"patient": ref, "encounterType": ids["vitals"], "location": ids["location"],
                                                                   "encounterDatetime": stamp(when), "obs": obs})
        if status not in (200, 201):
            return f"encounter {status}"
    return None


def repair(pat, ids, state):
    """Posts the visits a loaded patient is missing: before issue #12 a refused encounter went unnoticed."""
    ref = state[pat["id"]]
    status, found = send("GET", f"{OPENMRS}/ws/rest/v1/encounter?patient={ref}&v=custom:(encounterDatetime)")
    if status != 200:
        return f"encounters {status}"
    already = {e["encounterDatetime"] for e in found.get("results", [])}
    if all(stamp(w) in already for w in pat["visits"]):
        return "complete"
    return post_encounters(pat, ref, ids, frozenset(already)) or "repaired"


def numbered(files, state):
    """Patients not yet loaded, numbered on from the ones that are: the number picks the phone, so a later run never
    reuses a number an earlier run gave someone else."""
    return list(enumerate((p for p in files if p["id"] not in state), len(state) + 1))


def load_all(todo, ids, state, workers=WORKERS):
    """Loads (number, patient) pairs. A stop (Ctrl-C or SIGTERM) lets the patients in flight finish and saves the state
    file before it exits, so no patient OpenMRS holds is left out of it and loaded twice by the next run."""
    counts = {}
    pool = ThreadPoolExecutor(workers)
    try:
        for i, result in enumerate(pool.map(lambda a: load(a[1], a[0], ids, state), todo), 1):
            counts[result] = counts.get(result, 0) + 1
            if i % 100 == 0:
                print(f"{i} new {counts}", flush=True)
                save(state)
    finally:
        try:
            pool.shutdown(cancel_futures=True)
        finally:  # a stop delivered while the pool winds down must not skip the save
            save(state)
    return counts


def save(state):
    """Writes the state file whole or not at all, so a stop in the middle of a write cannot leave half a file."""
    with lock:
        with open(STATE + ".tmp", "w") as f:
            json.dump(state, f)
        os.replace(STATE + ".tmp", STATE)


def main():
    signal.signal(signal.SIGTERM, signal.default_int_handler)
    seed.wait_for_openmrs()
    if not os.path.exists(os.path.join(SOURCE, "patients.csv")):
        sys.exit(f"no Synthea CSV export in {SOURCE}")
    ids = dict(location=first("location", q="Outpatient Clinic")["uuid"], vitals=first("encountertype", q="Vitals")["uuid"],
               id_type=first("patientidentifiertype", q="OpenMRS ID")["uuid"], id_source=first("idgen/identifiersource", v="default")["uuid"], return_visit=concept(5096),
               concepts={c: concept(c) for c in set(LOINC_TO_CIEL.values())})
    files = read_population(ids["concepts"])[:LIMIT]
    print(f"{len(files)} living patients with readings in the last {DAYS} days", flush=True)
    state = json.load(open(STATE)) if os.path.exists(STATE) else {}
    if os.environ.get("REPAIR"):
        loaded = [p for p in files if p["id"] in state]
        counts = {}
        with ThreadPoolExecutor(WORKERS) as pool:
            for i, result in enumerate(pool.map(lambda p: repair(p, ids, state), loaded), 1):
                counts[result] = counts.get(result, 0) + 1
                if i % 100 == 0 or i == len(loaded):
                    print(f"repair {i}/{len(loaded)} {counts}", flush=True)
    counts = load_all(numbered(files, state), ids, state)
    counts["skipped"] = len(files) - sum(counts.values())
    print(f"done {counts}", flush=True)
    status, body = call("POST", f"{INTEGRATION}/v1/poll", {}, auth=False)
    print("poll:", status, body)


if __name__ == "__main__":
    main()
