sleep 2; s=$(date +%s); echo phonecheck > AutoTest/command.txt
cd $HOME/mnt/TitanGame
for i in $(seq 1 30); do sleep 5; [ $(stat -c %Y AutoTest/ios-deploy.txt) -gt $s ] && grep -qE "PHONECHECK DONE|FAILED" AutoTest/ios-deploy.txt && break; done
tail -1 AutoTest/ios-deploy.txt
