# Install the simulator build, run the self-check, copy results to Builds/simcheck/<time>. Pass "noinstall" to skip install.
cd /Users/ashanthikalutota/UnityProjects/TitanGame
SIM=934AF200-C218-4FB0-ADA5-73A141D2FA22; APP=com.tanishkalutota.thelastwall
xcrun simctl boot $SIM 2>/dev/null
xcrun simctl terminate $SIM $APP 2>/dev/null
[ "$1" != "noinstall" ] && xcrun simctl install $SIM Builds/simdd/Build/Products/Release-iphonesimulator/TheLastWall.app && echo installed
D=$(xcrun simctl get_app_container $SIM $APP data); echo "container $D"
mkdir -p "$D/Documents"; rm -rf "$D/Documents/phonecheck"; echo go > "$D/Documents/phonecheck.txt"
xcrun simctl launch --console-pty $SIM $APP > Builds/sim-console.txt 2>&1 &
LP=$!
sleep ${WAIT:-60}
xcrun simctl io $SIM screenshot Builds/sim-now.png >/dev/null 2>&1
kill $LP 2>/dev/null
OUT=Builds/simcheck/$(date +%H%M%S); mkdir -p $OUT; cp -R "$D/Documents/phonecheck/" $OUT/; echo $OUT > Builds/simcheck/latest.txt
ls $OUT; echo "console lines: $(wc -l < Builds/sim-console.txt)"
