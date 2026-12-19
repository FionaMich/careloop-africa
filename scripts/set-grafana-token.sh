#!/usr/bin/env bash
# Saves the Grafana Cloud OTLP settings into .env (git-ignored) without the token ever being shown, typed into chat
# or passed on a command line. Then restarts the collector so traces, metrics and logs also go to Grafana Cloud.
# Where to find the values: grafana.com, your stack, "OpenTelemetry" tile, "Configure". It shows the endpoint
# (https://otlp-gateway-prod-<region>.grafana.net/otlp), the instance ID (a number) and lets you create a token
# with the scopes metrics:write, logs:write and traces:write.
set -euo pipefail
cd "$(dirname "$0")/.."

read -rp "OTLP endpoint (https://otlp-gateway-....grafana.net/otlp): " endpoint
read -rp "Instance ID (a number): " instance
read -rsp "Access policy token (starts glc_, typing is hidden): " token; echo
[[ $endpoint == https://*.grafana.net/otlp ]] || { echo "the endpoint should look like https://otlp-gateway-prod-<region>.grafana.net/otlp" >&2; exit 1; }
[[ $instance =~ ^[0-9]+$ ]] || { echo "the instance ID is a number" >&2; exit 1; }
[[ $token == glc_* ]] || { echo "the token starts with glc_" >&2; exit 1; }

touch .env && chmod 600 .env
sed -i '/^GRAFANA_OTLP_/d' .env
printf 'GRAFANA_OTLP_ENDPOINT=%s\nGRAFANA_OTLP_INSTANCE_ID=%s\nGRAFANA_OTLP_TOKEN=%s\n' "$endpoint" "$instance" "$token" >> .env
echo "saved to .env; restarting the collector"
docker compose up -d --no-build --force-recreate otel-collector
