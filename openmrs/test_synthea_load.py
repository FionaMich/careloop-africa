"""Regression tests for the Synthea loader. Run: python3 -m unittest -v test_synthea_load"""
import json, os, signal, tempfile, threading, time, unittest
from http.server import BaseHTTPRequestHandler, HTTPServer

import synthea_load

ROW = "a2e1c85f-e237-3d79-0c1e-57c35bbc1e57,1946-03-29,,999-89-2466,S1,X1,Mrs.,Shantae970,Rose199,King743,,,D,white,nonhispanic,F,Franklin MA US,872 Herzog Approach,Stoughton,Massachusetts,Norfolk County,,00000,42.1,-71.1,727039.19,560379.15,41\n"


class AppendModeCsvTests(unittest.TestCase):
    def read(self, header):
        with tempfile.TemporaryDirectory() as d:
            with open(os.path.join(d, "patients.csv"), "w") as f:
                f.write((synthea_load.COLUMNS["patients.csv"] + "\n" if header else "") + ROW)
            return list(synthea_load.table("patients.csv", d))

    def test_a_headerless_append_mode_export_reads_the_same_as_a_headed_one(self):
        headed, headless = self.read(True), self.read(False)
        self.assertEqual(1, len(headless), "the first patient must not be swallowed as a header")
        self.assertEqual(headed, headless)
        self.assertEqual(("F", "1946-03-29", ""), (headless[0]["GENDER"], headless[0]["BIRTHDATE"], headless[0]["DEATHDATE"]))


class PhoneNumberingTests(unittest.TestCase):
    def test_a_second_run_numbers_new_patients_after_the_ones_already_loaded(self):
        files = [{"id": x} for x in "abcde"]
        state = {"a": "uuid-a", "c": "uuid-c", "e": "uuid-e"}
        self.assertEqual([(4, {"id": "b"}), (5, {"id": "d"})], synthea_load.numbered(files, state))

    def test_no_two_patients_across_two_runs_share_a_phone(self):
        first = synthea_load.numbered([{"id": f"p{i}"} for i in range(50)], {})
        state = {p["id"]: "uuid" for _, p in first}
        second = synthea_load.numbered([{"id": f"p{i}"} for i in range(0, 120, 2)], state)
        phones = [synthea_load.local_person({"id": p["id"], "gender": "F", "birthDate": "1970-01-01"}, n)["phone"] for n, p in first + second]
        self.assertEqual(len(phones), len(set(phones)))


class SavedButRefused(BaseHTTPRequestHandler):
    """OpenMRS after a retried POST: the first attempt saved the patient, so the retry is refused as a duplicate identifier."""
    known = {"10005R7": "uuid-saved-by-the-first-attempt"}

    def reply(self, status, body):
        self.send_response(status)
        self.send_header("Content-Type", "application/json")
        self.end_headers()
        self.wfile.write(json.dumps(body).encode())

    def do_POST(self):
        self.rfile.read(int(self.headers["Content-Length"]))
        self.reply(400, {"error": {"message": "Identifier 10005R7 already in use by another patient"}})

    def do_GET(self):
        ident = self.path.split("identifier=")[-1]
        self.reply(200, {"results": [{"uuid": self.known[ident]}] if ident in self.known else []})

    def log_message(self, *_):
        pass


class IdempotentPatientTests(unittest.TestCase):
    def create(self, ident):
        server = HTTPServer(("127.0.0.1", 0), SavedButRefused)
        threading.Thread(target=server.serve_forever, daemon=True).start()
        try:
            body = {"person": {}, "identifiers": [{"identifier": ident}]}
            return synthea_load.create_patient(body, f"http://127.0.0.1:{server.server_port}/openmrs")
        finally:
            server.shutdown()

    def test_a_retry_refused_because_the_first_attempt_saved_the_patient_uses_that_patient(self):
        self.assertEqual("uuid-saved-by-the-first-attempt", self.create("10005R7"))

    def test_a_refusal_with_no_patient_behind_it_is_still_a_failure(self):
        with self.assertRaisesRegex(RuntimeError, "patient 400"):
            self.create("99999X1")

    def test_a_refusal_says_why_openmrs_refused(self):
        with self.assertRaisesRegex(RuntimeError, "already in use"):
            self.create("99999X1")


class WholeNumberReadingTests(unittest.TestCase):
    def test_a_decimal_glucose_is_sent_as_a_whole_number_because_ciel_887_refuses_decimals(self):
        when = (synthea_load.NOW - synthea_load.timedelta(days=10)).strftime("%Y-%m-%dT%H:%M:%SZ")
        with tempfile.TemporaryDirectory() as d:
            open(os.path.join(d, "patients.csv"), "w").write(ROW)
            open(os.path.join(d, "observations.csv"), "w").write(
                f"{when},a2e1c85f-e237-3d79-0c1e-57c35bbc1e57,enc-1,laboratory,2339-0,Glucose,190.8,mg/dL,numeric\n"
                f"{when},a2e1c85f-e237-3d79-0c1e-57c35bbc1e57,enc-1,vital-signs,8480-6,Systolic,117.4,mm[Hg],numeric\n")
            open(os.path.join(d, "conditions.csv"), "w").write("")
            synthea_load.SOURCE, old = d, synthea_load.SOURCE
            try:
                people = synthea_load.read_population({887: "glucose-uuid", 5085: "systolic-uuid"})
            finally:
                synthea_load.SOURCE = old
        values = list(people[0]["visits"].values())[0]
        self.assertEqual({"glucose-uuid": 191, "systolic-uuid": 117}, values)
        self.assertTrue(all(isinstance(v, int) for v in values.values()))


class RefusedEncounter(SavedButRefused):
    def do_POST(self):
        self.rfile.read(int(self.headers["Content-Length"]))
        if "identifiersource" in self.path:
            self.reply(201, {"identifier": "10005R7"})
        elif self.path.endswith("/patient"):
            self.reply(201, {"uuid": "uuid-new"})
        else:
            self.reply(400, {"error": {"message": "Invalid Submission"}})

    def do_PUT(self):
        self.rfile.read(int(self.headers["Content-Length"]))
        self.send_response(204)
        self.end_headers()


class EncounterFailureTests(unittest.TestCase):
    def test_a_refused_encounter_is_reported_and_the_patient_is_kept_so_a_rerun_repairs_instead_of_duplicating(self):
        server = HTTPServer(("127.0.0.1", 0), RefusedEncounter)
        threading.Thread(target=server.serve_forever, daemon=True).start()
        base = f"http://127.0.0.1:{server.server_port}"
        saved = synthea_load.OPENMRS, synthea_load.MESSAGING, synthea_load.COMMUNITY
        synthea_load.OPENMRS, synthea_load.MESSAGING, synthea_load.COMMUNITY = base + "/openmrs", base, base
        try:
            pat = {"id": "sid-1", "gender": "F", "birthDate": "1970-01-01", "hiv": False, "visits": {synthea_load.datetime(2026, 4, 26, 11, 35): {"glucose-uuid": 191}}}
            ids = {"id_source": "src", "id_type": "t", "location": "l", "vitals": "v", "return_visit": None}
            state = {}
            result = synthea_load.load(pat, 1, ids, state)
        finally:
            synthea_load.OPENMRS, synthea_load.MESSAGING, synthea_load.COMMUNITY = saved
            server.shutdown()
        self.assertEqual("encounter 400", result)
        self.assertEqual({"sid-1": "uuid-new"}, state)


class HalfLoaded(RefusedEncounter):
    posted = []

    def do_GET(self):
        self.reply(200, {"results": [{"encounterDatetime": "2026-04-26T11:35:00.000+0000"}]})

    def do_POST(self):
        HalfLoaded.posted.append(json.loads(self.rfile.read(int(self.headers["Content-Length"])))["encounterDatetime"])
        self.reply(201, {"uuid": "enc"})


class RepairTests(unittest.TestCase):
    def test_repair_posts_only_the_visits_openmrs_does_not_have(self):
        server = HTTPServer(("127.0.0.1", 0), HalfLoaded)
        threading.Thread(target=server.serve_forever, daemon=True).start()
        saved = synthea_load.OPENMRS
        synthea_load.OPENMRS = f"http://127.0.0.1:{server.server_port}/openmrs"
        try:
            dt = synthea_load.datetime
            pat = {"id": "sid-1", "hiv": False, "visits": {dt(2026, 4, 26, 11, 35): {"g": 191}, dt(2026, 9, 1, 9, 0): {"g": 150}}}
            result = synthea_load.repair(pat, {"location": "l", "vitals": "v", "return_visit": None}, {"sid-1": "uuid-1"})
        finally:
            synthea_load.OPENMRS = saved
            server.shutdown()
        self.assertEqual("repaired", result)
        self.assertEqual(["2026-09-01T09:00:00.000+0000"], HalfLoaded.posted)


if __name__ == "__main__":
    unittest.main()


class StopMidRunTests(unittest.TestCase):
    def test_a_stop_saves_every_patient_already_loaded_and_starts_no_more(self):
        state_file, state = os.path.join(tempfile.mkdtemp(), "state.json"), {}
        original_load, original_state = synthea_load.load, synthea_load.STATE

        def load(pat, index, ids, state):
            if index == 2:
                signal.raise_signal(signal.SIGINT)
            time.sleep(0.2)
            with synthea_load.lock:
                state[pat["id"]] = f"ref-{index}"
            return "loaded"

        synthea_load.load, synthea_load.STATE = load, state_file
        try:
            with self.assertRaises(KeyboardInterrupt):
                synthea_load.load_all([(i, {"id": f"p{i}"}) for i in range(1, 11)], {}, state, workers=1)
        finally:
            synthea_load.load, synthea_load.STATE = original_load, original_state
        self.assertEqual(state, json.load(open(state_file)), "every patient loaded before the stop is in the state file")
        self.assertIn("p2", state)
        self.assertNotIn("p10", state, "no new patient is started after the stop")
