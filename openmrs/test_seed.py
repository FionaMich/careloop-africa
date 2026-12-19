"""Regression tests for the seed's HTTP helper (issue #9: the nightly e2e run crashed while OpenMRS was starting)."""
import threading, unittest
from http.server import BaseHTTPRequestHandler, HTTPServer

import seed


class Starting(BaseHTTPRequestHandler):
    def do_GET(self):
        self.send_response(200)
        self.send_header("Content-Type", "text/html")
        self.end_headers()
        self.wfile.write(b"<html>OpenMRS is starting</html>")

    def log_message(self, *_):
        pass


class SeedCallTests(unittest.TestCase):
    def test_a_starting_openmrs_that_answers_html_reads_as_not_ready_instead_of_crashing(self):
        server = HTTPServer(("127.0.0.1", 0), Starting)
        threading.Thread(target=server.serve_forever, daemon=True).start()
        try:
            status, body = seed.call("GET", f"http://127.0.0.1:{server.server_port}/openmrs/ws/rest/v1/session")
        finally:
            server.shutdown()
        self.assertEqual(status, 503)
        self.assertIn("starting", body)

    def test_nothing_listening_reads_as_not_ready(self):
        status, _ = seed.call("GET", "http://127.0.0.1:9/openmrs/ws/rest/v1/session")
        self.assertEqual(status, 503)


class CielTests(unittest.TestCase):
    def test_a_ciel_concept_uuid_is_its_code_padded_with_a_to_36_characters_for_three_digit_codes_too(self):
        # Issue #10: glucose (887) and viral load (856) were built 35 characters long, so OpenMRS answered 404.
        self.assertEqual(seed.CIEL(887), "887AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")
        self.assertEqual(seed.CIEL(5085), "5085AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")
        self.assertTrue(all(len(seed.CIEL(c)) == 36 for c in (856, 887, 5085, 5086, 5096, 165300)))


if __name__ == "__main__":
    unittest.main()
