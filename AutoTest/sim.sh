# from the sandbox: buildsim, then xcodebuild + simulator self-check. Needs ~5 min: run as two calls (sim.sh build; sim.sh run)
cd $HOME/mnt/TitanGame
if [ "$1" = build ]; then s=$(date +%s); echo buildsim > AutoTest/command.txt; for i in $(seq 1 33); do sleep 5; [ $(stat -c %Y AutoTest/build-ios.txt) -gt $s ] && grep -q "switched the editor back" AutoTest/build-ios.txt && break; done; grep RESULT AutoTest/build-ios.txt; fi
if [ "$1" = run ]; then cp AutoTest/simall.sh AutoTest/mac.sh; echo mac > AutoTest/command.txt; for i in $(seq 1 34); do sleep 5; grep -q "MAC DONE" AutoTest/mac-out.txt 2>/dev/null && break; done; grep -E "BUILD|error|installed|MAC DONE" AutoTest/mac-out.txt; fi
if [ "$1" = wait ]; then for i in $(seq 1 34); do sleep 5; grep -q "MAC DONE" AutoTest/mac-out.txt 2>/dev/null && break; done; grep -E "BUILD|error|installed|MAC DONE" AutoTest/mac-out.txt; fi
