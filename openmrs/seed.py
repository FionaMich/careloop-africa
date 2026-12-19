"""Seed the local OpenMRS 3 with the synthetic personas (docs/personas.md), the canary record, consents and a community worker.

Deterministic: a persona is found by name before it is created, so running twice changes nothing. All data is synthetic.
Standard library only, because it runs in python:3.12-slim inside Compose.
"""
import base64, json, os, sys, time, urllib.error, urllib.parse, urllib.request, uuid
from datetime import date, datetime, timedelta, timezone

OPENMRS = os.environ.get("OPENMRS_URL", "http://localhost:8090/openmrs")
AUTH = base64.b64encode(f"{os.environ.get('OPENMRS_USER', 'admin')}:{os.environ.get('OPENMRS_PASSWORD', 'Admin123')}".encode()).decode()
MESSAGING = os.environ.get("MESSAGING_URL", "http://localhost:8093")
COMMUNITY = os.environ.get("COMMUNITY_URL", "http://localhost:8092")
INTEGRATION = os.environ.get("OPENMRS_INTEGRATION_URL", "http://localhost:8094")
MARKET = os.environ.get("MARKET", "ke")
NOW = datetime.now(timezone.utc)
CIEL = lambda n: str(n).ljust(36, "A")  # a CIEL concept uuid is its code padded with A to 36 characters (issue #10)

# Synthetic phone numbers per market (the market pack validates the country code). Invented, not allocated numbers.
PHONES = {"ke": "+2547000001", "za": "+277000000", "ng": "+23470000000"}


def call(method, url, body=None, auth=True, ok=(200, 201)):
    data = json.dumps(body).encode() if body is not None else None
    req = urllib.request.Request(url, data=data, method=method, headers={"Content-Type": "application/json", "Accept": "application/json"})
    if auth:
        req.add_header("Authorization", f"Basic {AUTH}")
    try:
        with urllib.request.urlopen(req, timeout=60) as r:
            text = r.read().decode()
            try:
                return r.status, (json.loads(text) if text else None)
            except ValueError:  # OpenMRS answers 200 with an HTML page while it is still starting (issue #9)
                return 503, text[:400]
    except urllib.error.HTTPError as e:
        return e.code, e.read().decode()[:400]
    except (urllib.error.URLError, TimeoutError, ConnectionError) as e:
        return 503, str(e)


def rest(path, **q):
    url = f"{OPENMRS}/ws/rest/v1/{path}"
    if q:
        url += "?" + "&".join(f"{k}={urllib.parse.quote(str(v))}" for k, v in q.items())
    return call("GET", url)


def wait_for_openmrs():
    for _ in range(120):
        status, body = rest("session")
        if status == 200 and isinstance(body, dict) and body.get("authenticated"):
            return
        time.sleep(10)
    sys.exit("OpenMRS did not come up")


def first(path, **q):
    status, body = rest(path, **q)
    results = (body or {}).get("results", []) if status == 200 else []
    if not results and "q" in q and path == "patientidentifiertype":  # this resource ignores q; match the display name from the full list
        status, body = rest(path, v="default")
        results = [r for r in (body or {}).get("results", []) if status == 200 and isinstance(r, dict) and r.get("display", "").lower() == q["q"].lower()]
    return results[0] if results else None


def concept(ciel):
    for attempt in range(5):  # a busy OpenMRS times out (503 here); only a 404 means the dictionary lacks the concept
        status, body = rest(f"concept/{CIEL(ciel)}")
        if status != 503:
            break
        time.sleep(5 * (attempt + 1))
    if status != 200:  # skipped and said so; the rest of the seed still lands
        print(f"concept CIEL {ciel} not available ({status}); observations with it are skipped")
        return None
    return body["uuid"]


def new_identifier():
    source = first("idgen/identifiersource", v="default")
    status, body = call("POST", f"{OPENMRS}/ws/rest/v1/idgen/identifiersource/{source['uuid']}/identifier", {})
    return body["identifier"]


def ensure_patient(p, location, id_type):
    found = first("patient", q=p["family"], v="default")
    if found:
        return found["uuid"]
    person = {"names": [{"givenName": p["given"], "familyName": p["family"]}], "gender": p["gender"], "birthdate": p["birthdate"], "addresses": [{"cityVillage": p["city"], "country": p["country"]}]}
    body = {"person": person, "identifiers": [{"identifier": new_identifier(), "identifierType": id_type, "location": location, "preferred": True}]}
    status, created = call("POST", f"{OPENMRS}/ws/rest/v1/patient", body)
    if status not in (200, 201):
        sys.exit(f"patient create failed: {status} {created}")
    return created["uuid"]


def encounter(patient, enc_type, location, when, obs):
    obs = [o for o in obs if o["concept"]]
    if not obs:
        return
    body = {"patient": patient, "encounterType": enc_type, "location": location, "encounterDatetime": when.strftime("%Y-%m-%dT%H:%M:%S.000+0000"), "obs": obs}
    status, created = call("POST", f"{OPENMRS}/ws/rest/v1/encounter", body)
    if status not in (200, 201):
        sys.exit(f"encounter failed: {status} {created}")
    return created["uuid"]


def main():
    wait_for_openmrs()
    location = first("location", q="Outpatient Clinic")["uuid"]
    vitals = first("encountertype", q="Vitals")["uuid"]
    id_type = first("patientidentifiertype", q="OpenMRS ID")["uuid"]
    systolic, diastolic, glucose, viral_load, return_visit = (concept(c) for c in (5085, 5086, 887, 856, 5096))
    phone = PHONES[MARKET]

    personas = [
        # Wanjiku: hypertension and diabetes; a CHP measures 182/112 and refers her (the referral arrives through the fake CHT).
        dict(given="Wanjiku", family="Synthetic-Wanjiku", gender="F", birthdate="1968-03-14", city="Nyeri", country="Kenya", phone=phone + "01", lang="sw", chp="chp-nyeri-01",
             encounters=[(NOW - timedelta(days=1), [{"concept": systolic, "value": 182}, {"concept": diastolic, "value": 112}])]),
        # Otieno: on HIV treatment; a viral load of 12,000 came back and a return visit date passed. Nothing in these records names a condition.
        dict(given="Otieno", family="Synthetic-Otieno", gender="M", birthdate="1992-07-02", city="Kisumu", country="Kenya", phone=phone + "02", lang="en", chp="chp-kisumu-01", disclosure=True,
             encounters=[(NOW - timedelta(days=3), [{"concept": viral_load, "value": 12000}]), (NOW - timedelta(days=40), [{"concept": return_visit, "value": (NOW - timedelta(days=10)).date().isoformat()}])]),
        # Baraka, 16: no consent and no disclosure yet, so no message may go out (EC-MSG-03); his CHP gets the task instead.
        dict(given="Baraka", family="Synthetic-Baraka", gender="M", birthdate="2010-11-20", city="Kisumu", country="Kenya", phone=None, lang="sw", chp="chp-kisumu-01",
             encounters=[(NOW - timedelta(days=2), [{"concept": viral_load, "value": 4500}])]),
        # Thandiwe: readings in band, then a red flag from the app (the app sends it; here only her baseline).
        dict(given="Thandiwe", family="Synthetic-Thandiwe", gender="F", birthdate="1979-05-09", city="Soweto", country="South Africa", phone=phone + "03", lang="zu", chp="chw-soweto-01",
             encounters=[(NOW - timedelta(days=20), [{"concept": systolic, "value": 134}, {"concept": diastolic, "value": 86}])]),
        # Funmilayo: diabetes; a glucose of 14.2 mmol/L (256 mg/dL in CIEL 887) opens a loop; her daughter helps her.
        dict(given="Funmilayo", family="Synthetic-Funmilayo", gender="F", birthdate="1964-01-30", city="Ibadan", country="Nigeria", phone=phone + "04", lang="yo", chp="chew-ibadan-01",
             encounters=[(NOW - timedelta(days=1), [{"concept": glucose, "value": 256}])]),
        # Canary: distinctive values that must never appear in a log, event, trace or URL.
        dict(given="Canary", family="Zzyzx-Test", gender="F", birthdate="1900-01-01", city="Nowhere", country="Nowhere", phone=None, lang="en", chp=None,
             encounters=[(NOW - timedelta(days=1), [{"concept": systolic, "value": 199}, {"concept": diastolic, "value": 119}])]),
    ]

    refs = {}
    for p in personas:
        ref = ensure_patient(p, location, id_type)
        refs[p["given"]] = ref
        existing = first("encounter", patient=ref, v="default")
        if existing is None:
            for when, obs in p["encounters"]:
                encounter(ref, vitals, location, when, obs)
        if p["phone"]:
            status, body = call("PUT", f"{MESSAGING}/v1/consents/{ref}", {"phone": p["phone"], "language": p["lang"], "disclosureRecorded": p.get("disclosure", True), "birthYear": int(p["birthdate"][:4])}, auth=False)
            if status not in (200, 201):
                print(f"consent for {p['given']}: {status} {body}")
        if p["chp"]:
            call("PUT", f"{COMMUNITY}/v1/patients/{ref}/chp", {"chpRef": p["chp"]}, auth=False)
        print(f"{p['given']:10} {ref}")

    # The CHP's referral for Wanjiku, in the CHT's data_record shape (R-04 assumption, see docs/sections/05-community-referrals.md).
    report = {"_id": str(uuid.uuid5(uuid.NAMESPACE_URL, "careloop-africa/seed/referral/wanjiku")), "form": "referral", "reported_date": int((NOW - timedelta(hours=20)).timestamp() * 1000),
              "contact": {"_id": "chp-nyeri-01"}, "patient_id": "cht-" + refs["Wanjiku"][:8], "fields": {"openmrs_patient_uuid": refs["Wanjiku"], "referral_reason": "high-blood-pressure", "systolic": 182, "diastolic": 112}}
    call("POST", f"{COMMUNITY}/v1/cht/reports", report, auth=False)

    # One poll now, so the loops exist before anyone opens the worklist.
    status, body = call("POST", f"{INTEGRATION}/v1/poll", {}, auth=False)
    print("poll:", status, body)
    print(json.dumps({k: v for k, v in refs.items()}, indent=2))


if __name__ == "__main__":
    main()
