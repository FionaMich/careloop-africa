#!/usr/bin/env bash
# Render a terminal transcript as a JPG for the README: terminal-shot.sh "<title>" <in.txt> <out.jpg>
# Uses headless Chromium (no Pillow on this laptop) and the Remotion ffmpeg for the JPG.
set -euo pipefail
title=$1; src=$2; out=$3
CH=${CHROME:-$(ls -d ~/.cache/ms-playwright/chromium-*/chrome-linux*/chrome 2>/dev/null | tail -1)}
FF=${FFMPEG:-$(ls ../careloop/video/remotion/node_modules/@remotion/compositor-linux-x64-gnu/ffmpeg video/remotion/node_modules/@remotion/compositor-linux-x64-gnu/ffmpeg 2>/dev/null | head -1)}
tmp=$(mktemp -d); trap 'rm -rf "$tmp"' EXIT
body=$(sed -e 's/\x1b\[[0-9;]*m//g' -e 's/&/\&amp;/g; s/</\&lt;/g; s/>/\&gt;/g' \
  -e 's#^\(\$ .*\)$#<span class=c>\1</span>#' \
  -e 's#^\(.*\(succeeded\|Passed\|passed\|PASS\|no leaks found\|(healthy)\|failed: 0\).*\)$#<span class=g>\1</span>#' \
  -e 's#^\(.*\(FAIL\|failed: [1-9]\|error\|unhealthy\).*\)$#<span class=r>\1</span>#' "$src")
lines=$(wc -l < "$src"); h=$(( 60 + 22 * (lines + 2) ))
cat > "$tmp/t.html" <<HTML
<!doctype html><meta charset=utf-8><style>
body{margin:0;background:#181a20;font:15px/22px "DejaVu Sans Mono",monospace;color:#d6dae2}
.bar{height:42px;background:#262932;display:flex;align-items:center;padding-left:14px;gap:8px;color:#c8ccd4}
.bar i{width:14px;height:14px;border-radius:50%;display:inline-block}.bar span{margin-left:12px}
pre{margin:0;padding:18px;white-space:pre-wrap;word-break:break-all}.c{color:#82aaff}.g{color:#78dc8c}.r{color:#ff786e}
</style><div class=bar><i style=background:#ff5f56></i><i style=background:#ffbd2e></i><i style=background:#27c93f></i><span>$title</span></div><pre>$body</pre>
HTML
"$CH" --headless=new --no-sandbox --disable-gpu --hide-scrollbars --force-device-scale-factor=2 --window-size=1100,$h --screenshot="$tmp/t.png" "file://$tmp/t.html" >/dev/null 2>&1
mkdir -p "$(dirname "$out")"; "$FF" -y -loglevel error -i "$tmp/t.png" -q:v 3 "$out"; echo "$out"
