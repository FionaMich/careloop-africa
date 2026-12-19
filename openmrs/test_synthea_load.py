"""Regression tests for the Synthea loader. Run: python3 -m unittest -v test_synthea_load"""
import os, tempfile, unittest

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


if __name__ == "__main__":
    unittest.main()
