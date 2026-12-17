#!/usr/bin/env bash
# README screenshots from the running stack, with headless Chromium (Playwright's or the system's). Output: .github/readme/<section>/.
set -euo pipefail
G=${GATEWAY:-http://localhost:8080}
CH=${CHROME:-$(ls -d ~/.cache/ms-playwright/chromium-*/chrome-linux*/chrome 2>/dev/null | tail -1 || command -v chromium || command -v google-chrome)}
shot() { # url out width height
  mkdir -p "$(dirname "$3")"
  "$CH" --headless=new --no-sandbox --disable-gpu --hide-scrollbars --force-device-scale-factor=2 --window-size="$4,$5" --screenshot="$3" "$2" >/dev/null 2>&1
  echo "$3"
}
shot worklist "$G/worklist" .github/readme/04-loops-engine/worklist.png 1280 900
shot simulator "$G/simulator" .github/readme/06-messaging-sms-ussd/simulator.png 1100 900
shot openmrs "http://localhost:8090/openmrs/spa/login" .github/readme/02-openmrs-local/openmrs-login.png 1280 800
shot rabbit "http://localhost:15672" .github/readme/01-repo-ci-and-harness/rabbitmq.png 1280 800
