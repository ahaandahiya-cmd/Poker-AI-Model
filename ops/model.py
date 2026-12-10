"""Evaluate a community opening strategy for two-player Kuhn poker."""
import argparse
import itertools
import json
import math
import pathlib
import urllib.request
import urllib.parse
import xml.etree.ElementTree as ET

HISTORIES = ("", "p", "b", "pb")
DEALS = tuple(itertools.permutations(range(3), 2))
ROOT = pathlib.Path(__file__).resolve().parent.parent


def seed_policy(path):
    totals = [float(node.text) for node in ET.parse(path).findall("./Base/Sum/double")]
    if len(totals) != 24:
        raise ValueError("Expected twelve two-action information sets")
    return [b / (a + b) if a + b else .5 for a, b in zip(totals[::2], totals[1::2])]


def score(first, second):
    def value(a, b, h):
        if h == "bp":
            return 1
        if h == "pbp":
            return -1
        if h in ("bb", "pbb", "pp"):
            return (1 if a > b else -1) * (1 if h == "pp" else 2)
        seat = len(h) % 2
        p = (first, second)[seat][4 * (a, b)[seat] + HISTORIES.index(h)]
        return (1-p) * value(a, b, h+"p") + p * value(a, b, h+"b")
    return sum(value(a, b, "") for a, b in DEALS)/6


def balanced_score(policy, opponent):
    return (score(policy, opponent)-score(opponent, policy))/2


def response(opponent):
    best = [0]*12
    for seat, nodes in enumerate(((0, 3), (1, 2))):
        indexes = [r*4+n for r in range(3) for n in nodes]
        best_ev = -math.inf
        for actions in itertools.product((0, 1), repeat=6):
            trial = best.copy()
            for i, move in zip(indexes, actions):
                trial[i] = move
            ev = -score(opponent, trial) if seat else score(trial, opponent)
            if ev > best_ev:
                best_ev = ev
                best = trial
    return best


def fit(counts, base):
    if len(counts) != 24 or any(type(v) is not int or v < 0 for v in counts):
        raise ValueError("Malformed aggregate")
    return [(counts[i+1]+16*base[i//2])/(counts[i]+counts[i+1]+16) for i in range(0,24,2)]


def evaluate(snapshot, base, incumbent):
    if not snapshot.get("ready"):
        return {"promote": False, "reason": "Waiting for sufficient completed batches"}
    train = fit(snapshot["train"], base)
    holdout = fit(snapshot["holdout"], base)
    if sum(snapshot["train"]) < 32*64 or sum(snapshot["holdout"]) < 12*64:
        return {"promote": False, "reason": "Insufficient sample"}
    target = response(train)
    # Choose the largest allowed change on training data. Evaluate holdout once.
    valid = []
    for weight in (.025, .05, .075, .1):
        candidate = [(1-weight)*a+weight*b for a,b in zip(base,target)]
        worst = balanced_score(response(candidate),candidate)
        if worst <= .02:
            valid.append((balanced_score(candidate,train), candidate, worst))
    if not valid:
        return {"promote": False, "reason": "Exploitability limit"}
    _, candidate, risk = max(valid, key=lambda item:item[0])
    gain = balanced_score(candidate,holdout)-balanced_score(incumbent,holdout)
    return {"promote": gain >= .003, "gain_points_per_hand": gain,
            "exploitability": risk, "probabilities": candidate, "reason": "Held-out cold-start evaluation"}


def snapshot_from_service():
    config = json.loads((ROOT/"channel.json").read_text())
    if not config["collector"]:
        return {"ready": False}
    parsed = urllib.parse.urlparse(config["collector"])
    if parsed.scheme != "https" or not (parsed.hostname or "").endswith(".supabase.co"):
        raise ValueError("Invalid collector configuration")
    req = urllib.request.Request(config["collector"].rstrip("/")+"/rest/v1/rpc/tellbook_snapshot",
        data=b"{}", headers={"apikey": config["publishable_key"], "Content-Type":"application/json"})
    with urllib.request.urlopen(req, timeout=15) as reply:
        return json.loads(reply.read(65536))


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--apply", action="store_true")
    parser.add_argument("--test", action="store_true")
    args = parser.parse_args()
    base = seed_policy(ROOT/"dist/Tellbook.model.xml")
    if args.test:
        assert abs(score(base,base)+1/18)<.005
        assert balanced_score(response(base),base)<.015
        assert not evaluate({"ready":False},base,base)["promote"]
        # A synthetic overfolder strictly for the test process.
        counts = [x for _ in range(12) for x in (990,10)]
        outcome = evaluate({"ready":True,"train":counts,"holdout":counts},base,base)
        assert outcome["promote"] and outcome["exploitability"]<=.02
        assert not evaluate({"ready":True,"train":counts,"holdout":counts},base,outcome["probabilities"])["promote"]
        print("Passed baseline value, exact best response, promotion and no-gain rejection.")
        return
    path = ROOT/"community-policy.json"
    current = json.loads(path.read_text())
    report = evaluate(snapshot_from_service(),base,current["probabilities"] or base)
    print(json.dumps({k:v for k,v in report.items() if k!="probabilities"},indent=2))
    if args.apply and report["promote"]:
        policy = {"revision":current["revision"]+1,"probabilities":report["probabilities"]}
        path.write_text(json.dumps(policy,indent=2)+"\n",encoding="utf-8")


if __name__ == "__main__":
    main()

