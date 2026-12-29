#!/bin/bash
set -eu
run_guest(){
  local log
  log=$(podman run --rm --pull=never --network none --read-only --cap-drop all localhost/cloud-simulator:0.0.1)
  printf '%s\n' "$log" | grep '^CLOUD_READY Linux '
}
run_guest
run_guest & a=$!
run_guest & b=$!
wait "$a"
wait "$b"
