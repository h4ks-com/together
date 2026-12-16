#!/bin/bash
# Builds and runs Check.cs with the compiler that comes with Unity. ./run.sh [how many houses] [only this detail] [first]
cd "$(dirname "$0")/../.."; U="/c/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Data"; O=/tmp/w/housecheck; mkdir -p $O; D="$U/NetCoreRuntime/dotnet.exe"; V=$(ls "$U/NetCoreRuntime/shared/Microsoft.NETCore.App" | tail -1); R="$U/NetCoreRuntime/shared/Microsoft.NETCore.App/$V"
refs=""; for f in System.Private.CoreLib System.Runtime System.Collections System.Linq System.Console System.Runtime.Extensions System.Runtime.InteropServices netstandard mscorlib; do refs="$refs -r:$(cygpath -w "$R/$f.dll" | sed 's/ /\x01/g')"; done
T=Game/Assets/Scripts/Town; printf '%s\n' -nologo -optimize+ -langversion:9 -nostdlib -out:"$(cygpath -w $O/check.dll)" -t:exe -nowarn:0169,0414,1591,0219,0649 > $O/rsp; for r in $refs; do echo "\"${r//$'\x01'/ }\"" >> $O/rsp; done; echo "\"-r:$(cygpath -w "$U/Managed/UnityEngine/UnityEngine.CoreModule.dll")\"" >> $O/rsp
for f in tools/housecheck/Check.cs $T/Mason.cs $T/Fitter.cs $T/Fitter.Shop.cs $T/CanalHouse.cs; do [ -f $f ] && echo "\"$(cygpath -w $f)\"" >> $O/rsp; done
"$D" exec "$(cygpath -w "$U/DotNetSdkRoslyn/csc.dll")" "@$(cygpath -w $O/rsp)" | grep -v "^$" | head -40; [ "${PIPESTATUS[0]}" = 0 ] || exit 1
cp "$U/Managed/UnityEngine/UnityEngine.CoreModule.dll" "$U/Managed/UnityEngine/UnityEngine.SharedInternalsModule.dll" $O/ 2>/dev/null; echo "{\"runtimeOptions\":{\"framework\":{\"name\":\"Microsoft.NETCore.App\",\"version\":\"$V\"}}}" > $O/check.runtimeconfig.json; "$D" "$(cygpath -w $O/check.dll)" "$@"
