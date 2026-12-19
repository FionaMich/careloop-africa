#!/usr/bin/env bash
# End-to-end journey against the running stack (make up && make seed first). Exit code 1 on the first failed step.
# Wanjiku: CHT referral -> loop -> discreet SMS -> USSD reschedule -> loop Scheduled. Otieno: viral load loop on the worklist.
set -euo pipefail
G=${GATEWAY:-http://localhost:8080}
step() { printf '%-60s' "$1"; }
ok() { echo ok; }

# The background poller reads OpenMRS every 20 s. A first poll on a fresh OpenMRS walks all of its demo data and
# outlives the gateway's timeout, so the journey waits for the outcome instead of forcing a poll (issue #9).
step "OpenMRS -> FHIR -> loops: Otieno's viral load opens a loop"
for i in $(seq 1 120); do curl -fsS -m 30 "$G/loops/v1/worklist" 2>/dev/null | grep -q '"high-viral-load"' && break; sleep 10; done
curl -fsS -m 30 "$G/loops/v1/worklist" | grep -q '"high-viral-load"' || { echo "no viral load loop after 20 minutes"; exit 1; }
echo "ok (within $((i * 10)) s)"
step "worklist has at least one open loop"; n=$(curl -fsS "$G/loops/v1/worklist" | python3 -c 'import json,sys; d=json.load(sys.stdin); print(sum(len(p.get("loops",[])) for p in (d if isinstance(d,list) else d.get("patients",d.get("items",[])))))'); test "$n" -ge 1; echo "ok ($n)"
step "run the loop clock so first contacts go out"; curl -fsS -X POST "$G/loops/v1/clock/tick" >/dev/null; ok
step "no message text names a condition, medicine, clinic type or result"
curl -fsS "$G/messaging/v1/simulator/inbox?phone=%2B254700000101" | python3 -c '
import json,sys,re
msgs=json.load(sys.stdin); texts=[m.get("text","") for m in (msgs if isinstance(msgs,list) else msgs.get("messages",[]))]
assert texts, "no SMS reached Wanjiku"
bad=[t for t in texts if re.search(r"(?i)\b(hiv|arv|viral|pressure|shinikizo|ukimwi|diabetes|kisukari|ccc|result)\b", t)]
assert not bad, bad
print("ok (%d messages)" % len(texts))'
step "USSD: choose a day and confirm"
for text in "" "2" "2*1" "2*1*1"; do
  # The JSON route the phone simulator uses; the form-encoded Africa's Talking callback is behind its token.
  out=$(curl -fsS -X POST "$G/messaging/v1/ussd" -H 'content-type: application/json' -d "{\"sessionId\":\"e2e-$$\",\"phoneNumber\":\"+254700000101\",\"text\":\"$text\"}")
done
case "$out" in END*) ok;; *) echo "failed: $out"; exit 1;; esac
step "Wanjiku's loop is now Scheduled"; sleep 3
# `cmd && ok` never fails under set -e, so this step passed without checking anything since it was written (issue #16).
curl -fsS "$G/loops/v1/worklist" | grep -q '"Scheduled"' || { echo "failed: no loop is Scheduled after the USSD confirm"; exit 1; }; ok
step "canary values never appear in service logs"
if docker compose logs --no-color 2>/dev/null | grep -qE "Zzyzx|\+000700999001|CANARY-0001"; then echo "LEAK"; exit 1; fi; ok
echo "journey complete"
