# build + deploy + phonecheck, all in one. Usage: bash AutoTest/phone.sh
cd $HOME/mnt/TitanGame
s=$(date +%s); echo buildios > AutoTest/command.txt
for i in $(seq 1 30); do sleep 5; [ $(stat -c %Y AutoTest/build-ios.txt) -gt $s ] && grep -q "switched the editor back\|Failed\|FAILED" AutoTest/build-ios.txt && break; done
grep RESULT AutoTest/build-ios.txt
sleep 2; s=$(date +%s); echo iosdeploy > AutoTest/command.txt
for i in $(seq 1 60); do sleep 5; [ $(stat -c %Y AutoTest/ios-deploy.txt) -gt $s ] && grep -qE "DEPLOY DONE|FAILED" AutoTest/ios-deploy.txt && break; done
tail -1 AutoTest/ios-deploy.txt
sleep 2; s=$(date +%s); echo phonecheck > AutoTest/command.txt
for i in $(seq 1 30); do sleep 5; [ $(stat -c %Y AutoTest/ios-deploy.txt) -gt $s ] && grep -qE "PHONECHECK DONE|FAILED" AutoTest/ios-deploy.txt && break; done
tail -1 AutoTest/ios-deploy.txt
