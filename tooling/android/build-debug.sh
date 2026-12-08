#!/usr/bin/env bash
set -euo pipefail
for attempt in 1 2 3; do
  log=$(mktemp)
  if flutter build apk --debug 2>&1 | tee "$log"; then
    rm -f "$log"
    test -s build/app/outputs/flutter-apk/app-debug.apk
    exit 0
  fi
  if ! grep -Eq 'status code 429|HTTP[^0-9]*429|Too Many Requests' "$log" || [[ "$attempt" == 3 ]]; then
    rm -f "$log"
    exit 1
  fi
  rm -f "$log"
  sleep "$((attempt * 30))"
done
exit 1
