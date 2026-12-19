"""Regression tests for the Synthea loader. Run: python3 -m unittest -v test_synthea_load"""
import json, os, tempfile, threading, unittest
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


if __name__ == "__main__":
    unittest.main()
