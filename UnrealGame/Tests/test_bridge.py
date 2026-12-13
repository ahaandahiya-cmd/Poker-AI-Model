"""Exercise the packaged local protocol in separate processes and isolated databases."""
import base64
import json
import os
import sqlite3
from pathlib import Path
import subprocess
import tempfile
import unittest

EXE = Path(__file__).resolve().parents[1] / "Binaries/Win64/Tellbook.Intelligence.exe"


class TableTest(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.env = dict(os.environ, TELLBOOK_DATA_DIR=temp.name)

    def send(self, command, state=None, reject=False, **fields):
        message = dict(protocol=1, command=command, **fields)
        if state:
            message.update(id=state["Id"], revision=state["Revision"], actor=state["Actor"])
            if state.get("readyToken"):
                message["readyToken"] = state["readyToken"]
        arg = base64.b64encode(json.dumps(message).encode()).decode()
        run = subprocess.run([EXE, arg], capture_output=True, timeout=15, env=self.env)
        response = json.loads(run.stdout.decode("utf-8-sig"))
        self.assertEqual(response["ok"], not reject, response)
        self.assertEqual(run.returncode, int(reject), response)
        return response.get("view")

    def play(self, count, humans):
        self.assertFalse(self.send("view")["active"])
        opening = dict(count=count, humans=humans, difficulty="Quick", names=["A", "B", "C", "D"])
        state = self.send("start", **opening)
        self.assertEqual(len(state["seats"]), count)
        self.assertEqual(sum(p["human"] for p in state["seats"]), humans)
        self.assertTrue(all(s["Stack"] + s["Round"] == 1000 for s in state["seats"]))
        steps = 0
        while state["stage"] != "Complete":
            self.assertLess(steps, 80)
            steps += 1
            self.assertEqual(self.send("view"), state)
            self.assertEqual(sum(p["Stack"] for p in state["seats"]) + state["pot"], count * 1000)
            self.assertGreaterEqual(min(p["Stack"] for p in state["seats"]), 0)
            public_board = state["board"]
            self.assertEqual(len(set(public_board)), len(public_board))
            if state["human"]:
                self.send("ai", state, reject=True)
                if humans > 1:
                    self.assertTrue(state["curtain"])
                    self.assertFalse(any(p["pocket"] for p in state["seats"]))
                    self.send("act", state, move="Fold", reject=True)
                    state = self.send("ready", state)
                    self.assertTrue(state["readyToken"])
                    # A new reader locks the shared table again, including for a stale client.
                    self.send("view")
                    self.send("act", state, move="Fold", reject=True)
                    state = self.send("ready", state)
                actor = state["Actor"]
                self.assertEqual([i for i,p in enumerate(state["seats"]) if p["pocket"]], [actor])
                self.assertEqual(len(set(public_board + state["seats"][actor]["pocket"])), len(public_board) + 2)
                move = "Check" if "Check" in state["moves"] else "Call"
                prior = state
                state = self.send("act", state, move=move)
                self.send("act", prior, move=move, reject=True)
            else:
                for i, p in enumerate(state["seats"]):
                    if i != 0 or humans > 1:
                        self.assertEqual(p["pocket"], [])
                state = self.send("ai", state)
        self.assertEqual(sum(p["Stack"] for p in state["seats"]), count * 1000)
        self.assertEqual(len(self.send("history")["rows"]), 1)
        stats = self.send("stats")["rows"]
        self.assertEqual(sum(int(row[4]) for row in stats), 0)
        self.assertTrue(all(int(row[2]) == 1 for row in stats))
        replacement = self.send("start", state, **opening)
        self.assertNotEqual(replacement["Id"], state["Id"])
        self.assertTrue(all(s["Stack"] + s["Round"] == 1000 for s in replacement["seats"]))
        self.assertEqual(len(self.send("history")["rows"]), 1)
        self.assertEqual([r[:5] for r in self.send("stats")["rows"]], [r[:5] for r in stats])

    def test_guest_can_hand_seat_to_ai(self):
        state = self.send("start", count=4, humans=4)
        if state["Actor"] == 0:
            state = self.send("ready", state)
            state = self.send("act", state, move="Call")
        actor = state["Actor"]
        self.assertGreater(actor, 0)
        self.send("leave", state, reject=True)
        state = self.send("leave", self.send("ready", state))
        self.assertEqual(state["Actor"], actor)
        self.assertFalse(state["seats"][actor]["human"])
        self.assertFalse(any(p["pocket"] for p in state["seats"]))
        self.assertGreater(self.send("ai", state)["Revision"], state["Revision"])

    def test_solo(self):
        self.play(2, 1)

    def test_default(self):
        self.assertFalse(self.send("memory")["remember"])
        self.assertTrue(self.send("remember")["remember"])
        self.play(4, 1)
        db = sqlite3.connect(Path(self.env["TELLBOOK_DATA_DIR"]) / "holdem.sqlite3")
        try:
            profiles = db.execute("SELECT observer,opponent,choices,pressure FROM tendencies").fetchall()
            self.assertTrue(profiles)
            self.assertTrue(all(p[1] == "human/A" and p[2] >= p[3] for p in profiles))
            self.assertFalse(self.send("forget")["remember"])
            self.assertEqual(db.execute("SELECT COUNT(*) FROM tendencies").fetchone()[0], 0)
        finally:
            db.close()

    def test_mixed(self):
        self.play(4, 2)

    def test_all_humans(self):
        self.play(4, 4)


if __name__ == "__main__":
    unittest.main(verbosity=2)
