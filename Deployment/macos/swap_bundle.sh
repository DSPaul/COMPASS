#!/bin/sh
# Swaps the COMPASS.app bundle for an updated one, started by UpdateService right before the app shuts down.
# A running app cannot safely replace itself, so this waits for it to exit first.
# The old bundle is only deleted once the new one launched, otherwise it is put back,
# so a failed update never leaves the user without an app.
#
# Usage: swap_bundle.sh <app pid> <current bundle> <new bundle> <backup bundle>

APP_PID="$1"
CURRENT_BUNDLE="$2"
NEW_BUNDLE="$3"
BACKUP_BUNDLE="$4"

WAITED_SECONDS=0
while kill -0 "$APP_PID" 2>/dev/null; do
  sleep 1
  WAITED_SECONDS=$((WAITED_SECONDS + 1))
  if [ "$WAITED_SECONDS" -ge 60 ]; then exit 1; fi
done

rm -rf "$BACKUP_BUNDLE"
if ! mv "$CURRENT_BUNDLE" "$BACKUP_BUNDLE"; then
  open "$CURRENT_BUNDLE"
  exit 1
fi

if mv "$NEW_BUNDLE" "$CURRENT_BUNDLE"; then
  if open "$CURRENT_BUNDLE"; then
    rm -rf "$BACKUP_BUNDLE"
    exit 0
  fi
  rm -rf "$CURRENT_BUNDLE"
fi

mv "$BACKUP_BUNDLE" "$CURRENT_BUNDLE"
open "$CURRENT_BUNDLE"
exit 1