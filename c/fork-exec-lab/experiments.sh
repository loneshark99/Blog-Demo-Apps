#!/bin/sh
# experiments.sh - see 137 from the shell itself, no C needed.
# Run: sh experiments.sh
set -u

echo "1) Normal exit:"
sh -c 'exit 3'
echo "   shell sees $? (the app chose 3)"

echo "2) Killed by SIGKILL (9):"
sleep 30 &
pid=$!
kill -9 "$pid"
wait "$pid" 2>/dev/null
echo "   shell sees $? (128 + 9: the app did not exit, it was killed)"

echo "3) Killed by SIGTERM (15):"
sleep 30 &
pid=$!
kill -TERM "$pid"
wait "$pid" 2>/dev/null
echo "   shell sees $? (128 + 15)"

echo "Same decode kubectl shows as exit code 137 / OOMKilled."
