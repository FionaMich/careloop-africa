#!/usr/bin/env bash
# Generates a Synthea population of POPULATION people who have essential hypertension or type 2 diabetes
# (openmrs/synthea-keep-ncd.json), in chunks of CHUNK appended to one CSV export, at the lowest CPU and disk priority
# so the laptop stays usable. Each chunk has its own seed, so the whole population is reproducible.
# Usage: scripts/synthea-population.sh <market> [population] [chunk]
set -euo pipefail
market=${1:?market}; population=${2:-10000}; chunk=${3:-2000}
jar=${SYNTHEA_JAR:-$HOME/.cache/synthea/synthea-with-dependencies.jar}
out=openmrs/synthea/$market
done_file=$out/chunks-done
mkdir -p "$out"; touch "$done_file"
for ((i = 0; i * chunk < population; i++)); do
  grep -qx "$i" "$done_file" && continue
  echo "chunk $((i + 1)) of $(((population + chunk - 1) / chunk)): $chunk people"
  nice -n 19 ionice -c3 java -Xmx1g -jar "$jar" -s $((20261219 + i)) -cs $((20261219 + i)) -p "$chunk" -a 25-85 \
    -k openmrs/synthea-keep-ncd.json --exporter.baseDirectory="$out" --exporter.years_of_history=1 \
    --exporter.fhir.export=false --exporter.csv.export=true --exporter.csv.append_mode=true \
    --exporter.csv.included_files=patients.csv,observations.csv,conditions.csv --generate.only_alive_patients=true --generate.thread_pool_size=2 | grep -E "^Records:"
  echo "$i" >> "$done_file"
done
