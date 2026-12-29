#!/bin/bash
set -eu
export WAYLAND_DISPLAY=cloud-sim-test-$$
export GDK_BACKEND=wayland
export WEBKIT_DISABLE_DMABUF_RENDERER=1
weston --backend=headless --socket="$WAYLAND_DISPLAY" --idle-time=0 --no-config >/dev/null 2>&1 &
compositor=$!
trap 'kill "$compositor" 2>/dev/null || true' EXIT
sleep 2
CLOUD_SMOKE=1 timeout 90 src-tauri/target/debug/cloud-simulator
