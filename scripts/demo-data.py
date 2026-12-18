#!/usr/bin/env python3
"""Fill the running stack with understandable synthetic data without OpenMRS: consents, community workers, CHT referrals,
one patient's phone signed in to the app with a red-flag reading, the clock ticked so SMS go out, and one USSD reply.
Patient refs are facility-number style and carry no name. Run it twice and nothing doubles (every id is fixed)."""
import json, sys, time, urllib.request, urllib.error

G = "http://localhost:8080"
DAY_MS = 86_400_000
NOW_MS = int(time.time() * 1000)

def call(method, url, body=None, token=None, raw=False):
    data = None if body is None else json.dumps(body).encode()
    req = urllib.request.Request(url, data=data, method=method, headers={"content-type": "application/json", **({"authorization": f"Bearer {token}"} if token else {})})
    try:
        with urllib.request.urlopen(req, timeout=30) as r:
            text = r.read().decode()
            return r.status, (text if raw else (json.loads(text) if text else None))
    except urllib.error.HTTPError as e:
        return e.code, e.read().decode()

# ref, local phone (None = no phone), language, community worker, referral (reason, systolic, diastolic, hours ago)
PERSONAS = [
    ("KE-NYR-00412", "0700000101", "sw", "chp-nyeri-01",   ("high-blood-pressure", 182, 112, 20)),   # Wanjiku
    ("KE-KSM-01877", "0700000102", "en", "chp-kisumu-01",  ("missed-visit", None, None, 44)),        # Otieno
    ("KE-KSM-02230", None,         "sw", "chp-kisumu-01",  ("community-referral", None, None, 30)),  # Baraka, 16, no phone
    ("KE-NYR-00988", "0700000105", "sw", "chp-nyeri-01",   ("high-blood-pressure", 164, 102, 6)),    # Akinyi
    ("KE-MSA-00351", "0700000106", "en", "chp-mombasa-01", ("high-blood-pressure", 190, 118, 2)),    # Mwangi
]

for ref, phone, lang, chp, (reason, sys_, dia, hours) in PERSONAS:
    if phone:
        s, b = call("PUT", f"{G}/messaging/v1/consents/{ref}", {"phone": phone, "language": lang, "disclosureRecorded": True, "birthYear": 1970,
                                                                  # Akinyi said no to campaigns: the care desk shows the separate yes.
                                                                  "campaignsAllowed": ref != "KE-NYR-00988"})
        assert s in (200, 201), (ref, s, b)
    s, _ = call("PUT", f"{G}/community/v1/patients/{ref}/chp", {"chpRef": chp}); assert s == 204, (ref, s)
    report = {"_id": f"demo-referral-{ref}", "form": "referral", "reported_date": NOW_MS - hours * 3_600_000, "contact": {"_id": chp},
              "patient_id": f"cht-{ref.lower()}", "fields": {"openmrs_patient_uuid": ref, "referral_reason": reason, **({"systolic": sys_, "diastolic": dia} if sys_ else {})}}
    s, b = call("POST", f"{G}/community/v1/cht/reports", report); assert s in (200, 201), (ref, s, b)
    print(f"{ref}: consent={'yes' if phone else 'no'} chp={chp} referral={reason}")

# What OpenMRS would have told us. openmrs-integration polls OpenMRS for return visits and medication orders and publishes
# ReturnVisitScheduled and MedicationRequested; here the same two events go onto its exchange directly (RabbitMQ management API,
# local only), so the app's Appointments and Reminders and the loops' missed-visit and missed-refill timers are filled without OpenMRS.
import base64, datetime, uuid
RABBIT = "http://127.0.0.1:15672/api/exchanges/%2F/careloop.openmrs-integration/publish"
def publish(kind, body):
    eid = str(uuid.uuid5(uuid.NAMESPACE_URL, f"careloop-africa-demo/{kind}/{body['patientRef']}/{body.get('sourceRef') or body.get('requestRef')}"))
    body = {"eventId": eid, "occurredAt": datetime.datetime.now(datetime.timezone.utc).isoformat(), "version": 1, **body}
    payload = {"properties": {"content_type": "application/json", "message_id": eid, "type": kind, "headers": {"message-type": kind, "id": eid, "source": "openmrs-integration", "content-type": "application/json"}},
               "routing_key": "", "payload": json.dumps(body), "payload_encoding": "string"}
    req = urllib.request.Request(RABBIT, data=json.dumps(payload).encode(), method="POST", headers={"content-type": "application/json", "authorization": "Basic " + base64.b64encode(b"guest:guest").decode()})
    with urllib.request.urlopen(req, timeout=30) as r: assert json.loads(r.read())["routed"], kind
# ref -> (next return visit, day the current supply runs out)
CHART = {"KE-NYR-00412": ("2026-12-18", "2026-12-29"), "KE-KSM-01877": ("2026-12-22", "2027-01-12"), "KE-KSM-02230": ("2026-12-19", "2026-12-26"),
         "KE-NYR-00988": ("2027-01-06", "2027-01-20"), "KE-MSA-00351": ("2026-12-18", "2026-12-29")}
for ref, (visit, supply) in CHART.items():
    publish("ReturnVisitScheduled", {"patientRef": ref, "sourceRef": f"demo-visit-{ref}", "date": visit})
    publish("MedicationRequested", {"patientRef": ref, "requestRef": f"demo-med-{ref}", "supplyEndsAt": f"{supply}T00:00:00+00:00"})
print("published a return visit and a medication order for every persona (consumed within about a minute)")

# Otieno signs his phone in to the app and sends a red-flag reading from home. Earlier demo devices are revoked first so a rerun binds cleanly.
otieno = PERSONAS[1]
call("POST", f"{G}/patient-api/v1/patients/{otieno[0]}/revoke")
s, b = call("POST", f"{G}/patient-api/v1/auth/start", {"phone": otieno[1]}); assert s == 202, (s, b)
time.sleep(2)
s, inbox = call("GET", f"{G}/messaging/v1/simulator/inbox?phone={otieno[1]}"); assert s == 200, (s, inbox)
code = next(w for m in reversed(inbox) for w in m["text"].replace(".", " ").split() if w.isdigit() and len(w) == 6)
s, b = call("POST", f"{G}/patient-api/v1/auth/verify", {"phone": otieno[1], "code": code, "deviceLabel": "Tecno Spark (demo)"})
assert s == 200 and b.get("status") == "Active", (s, b)
token = b["token"]
s, b = call("POST", f"{G}/patient-api/v1/sync", {"events": [{"clientId": "demo-reading-otieno-1", "kind": "reading", "payload": {"code": "85354-9", "systolic": 176, "diastolic": 108}, "at": "2026-12-17T03:40:00Z"},
                                                        {"clientId": "demo-dose-otieno-1", "kind": "dose", "payload": {"medicineRef": "demo", "slot": "2026-12-17T07"}, "at": "2026-12-17T04:05:00Z"}]}, token)
assert s == 200, (s, b)
print(f"{otieno[0]}: app signed in, red-flag reading sent, accepted={len(b['accepted'])}")

time.sleep(3)  # let the outbox deliver the referrals before the clock runs
s, b = call("POST", f"{G}/loops/v1/clock/tick", {}); assert s == 200, (s, b); print("clock tick:", b)
time.sleep(3)

# Wanjiku dials the USSD menu and chooses another day; Akinyi replies 1 by SMS.
sid = f"demo-ussd-{NOW_MS}"
for step in ["", "2", "2*1", "2*1*1"]:
    s, text = call("POST", f"{G}/messaging/v1/ussd", {"sessionId": sid, "phoneNumber": PERSONAS[0][1], "text": step}, raw=True)
    print("ussd>", step or "(dial)", "->", text.replace("\n", " | "))
s, b = call("POST", f"{G}/messaging/v1/gateway/inbound", {"from": PERSONAS[3][1], "text": "1"}); print("sms 1 from Akinyi:", s)

time.sleep(2)
s, rows = call("GET", f"{G}/loops/v1/worklist"); assert s == 200
print(f"\nworklist: {len(rows)} patients, {sum(len(r['loops']) for r in rows)} open loops")
for r in rows:
    for l in r["loops"]:
        print(f"  {r['patientRef']}  {l['type']:<14} {l['reasonCode']:<22} {l['triggerValue']:<10} {l['status']:<10} owner={l['ownerLabel']}")
for ref, phone, *_ in PERSONAS:
    if phone:
        s, inbox = call("GET", f"{G}/messaging/v1/simulator/inbox?phone={phone}")
        print(f"inbox {phone}: {len(inbox)} message(s)")
