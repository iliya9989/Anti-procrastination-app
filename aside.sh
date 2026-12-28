#!/usr/bin/env bash
# Runs the checks on desktops nobody sees, several parts at the same time: the person can go on working or flying.
#   ./aside.sh                everything except the checks that need the real keyboard and mouse
#   ./aside.sh quick          the logic and the pages, without starting the program
#   ./aside.sh "filter" ...   only the checks of these filters, each on its own desktop, for example "FullyQualifiedName~ScreenRulesTests"
#   ./aside.sh -- command     any other command
# The program has to be built already: ./dev.sh build. What each part has said is kept in .tools/aside.
# Another build can be tried through FOCUS_ROCKET_EXE.
cd "$(dirname "$0")" || exit 1
export DOTNET_ROOT="$PWD/.tools/dotnet" DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_CLI_HOME="$PWD/.tools/home" DOTNET_MULTILEVEL_LOOKUP=0 FOCUS_ROCKET_ASIDE=1
mkdir -p .tools/programs .tools/aside
if [ ! .tools/programs/Aside.exe -nt tests/aside/Aside.cs ]; then
  MSYS2_ARG_CONV_EXCL='*' /c/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe /nologo /platform:x64 "/out:$(cygpath -w .tools/programs/Aside.exe)" "$(cygpath -w tests/aside/Aside.cs)" || exit 1
fi

unseen() { # the number of the part and its command line
  local dir=".tools/aside/$1"; mkdir -p "$dir/program"; cp -rpu src/FocusRocket.App/bin/Debug/net10.0-windows/. "$dir/program/" # a part stops only its own copy of the program. With the times of the files, otherwise an old copy may look newer
  FOCUS_ROCKET_PART=$1 FOCUS_ROCKET_EXE="${FOCUS_ROCKET_EXE:-$(cygpath -w "$PWD/$dir/program/FocusRocket.exe")}" ASIDE_NAME="FocusRocketChecks$1" ASIDE_LINE="$2" .tools/programs/Aside.exe > "$dir/log.txt" 2>&1
}

part() { # the number of the part and its filter, or a command after --
  local line="\"$(cygpath -w "$DOTNET_ROOT/dotnet.exe")\" test --no-build --logger \"console;verbosity=normal\" --filter \"($2)&needs!=nobody\"" code
  [ "$2" = "--" ] && line="$3"
  unseen "$1" "$line"; code=$?
  if [ "$2" = "--" ]; then cat ".tools/aside/$1/log.txt"; else grep -E "^\s+(Passed FocusRocket\.Tests\.(Screen|Watcher)|Failed FocusRocket)|stopped after|did not start|no desktop|No test matches" ".tools/aside/$1/log.txt" | sed -E "s/^ +/  /; s/FocusRocket\.Tests\.//"; fi
  echo "part $1: code $code"; return $code
}

T=FullyQualifiedName; all=0; bad=0; list=()
quick=("kind!=screen&kind!=look&kind!=long&kind!=setup&$T!~Nothing_is_cut_off" "$T~Nothing_is_cut_off_in_Russian" "$T~Nothing_is_cut_off_in_English" "$T~Nothing_is_cut_off_in_Czech")
screen=("$T~ScreenRulesTests.Check_" "$T~ScreenFlightTests&$T!~ScreenFlightTests.A_" "$T~ScreenFlightTests.A_" "$T~ScreenRulesTests&$T!~ScreenRulesTests.Check&$T!~never_late|$T~WatcherTests" "$T~ScreenRulesTests.Checks_"
  "$T~ScreenFailureTests" "$T~ScreenPagesTests" "$T~ScreenRandomTests" "$T~ScreenChromeMoreTests.O|$T~ScreenChromeMoreTests.The" "$T~ScreenChromeTests" "$T~ScreenChromeMoreTests&$T!~ScreenChromeMoreTests.O&$T!~ScreenChromeMoreTests.The")
A=$T~ScreenAwardsTests # every achievement is earned in the real program
awards=("$A.For_flights" "$A.For_rows|$A.For_comebacks" "$A.For_clean|$A.No_" "$A.For_days|$A.For_long" "$A.For_a_day" "$A.For_subjects|$A.For_eight" "$A.For_pomodoro|$A.For_special|$A.Far")
case "$1" in
  --) shift; part 30 -- "$*"; exit ;;
  quick) parts=("${quick[@]}") ;;
  "") parts=("${quick[@]}" "${screen[@]}" "${awards[@]}" "node tests/extension/run.mjs" "$T~.InstallerTests.A" "$T~.InstallerTests&$T!~.InstallerTests.A") ;; # the installer is checked as setup.sh has built it
  *) parts=("$@"); all=29 ;; # their logs do not overwrite the logs of the whole run
esac
first=$((all + 1))
for f in "${parts[@]}"; do
  while [ "$(jobs -rp | wc -l)" -ge 6 ]; do wait -n; done # more at once would be too much for the laptop
  all=$((all + 1)); if [[ "$f" == node* ]]; then part $all -- "$f" & else part $all "$f" & fi; list+=($!)
done
for j in "${list[@]}"; do wait "$j" || bad=1; done
if [ -z "$1" ]; then all=$((all + 1)); part $all "$T~never_late" || bad=1; fi # it measures tenths of a second, so it needs the laptop without the other parts
passed=$(for ((n = first; n <= all; n++)); do cat ".tools/aside/$n/log.txt"; done | grep -cE '^\s+Passed FocusRocket|^ok ')
[ $bad = 0 ] && echo "all $passed checks have passed" || echo "something has failed"; exit $bad
