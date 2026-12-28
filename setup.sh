#!/usr/bin/env bash
# Builds publish/FocusRocketSetup-<version>.exe: one file that installs the program and can be given to friends.
#   ./setup.sh          builds the program anew and packs it
#   ./setup.sh again    packs the program that was built the last time: only the installer itself has changed
# Everything it needs is in .tools and in Windows itself, nothing is downloaded.
cd "$(dirname "$0")" || exit 1
set -e
version=$(sed -n 's|.*<Version>\(.*\)</Version>.*|\1|p' Directory.Build.props)
work=.tools/setup; app=$work/app; framework='C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
mkdir -p "$work" publish

if [ "$1" != again ]; then
  [ -d "$app" ] && mv "$app" "$work/old-$(date +%s)"
  ./dev.sh publish src/FocusRocket.App -c Release -r win-x64 --self-contained -o "$app" | grep -E "error|warning" && exit 1
  cmd //c "for /d %d in ($(cygpath -w "$work")\old-*) do @rd /s /q %d"
fi
rm "$app"/*.pdb 2>/dev/null || true

printf 'using System.Reflection;\n[assembly: AssemblyVersion("%s.0")]\n[assembly: AssemblyFileVersion("%s")]\n' "$version" "$version" > "$work/Version.cs"

compile() { # the name of the program, then its additional parts
  local out=$1; shift
  {
    printf '%s\n' -nologo -nostdlib+ -target:winexe -platform:x64 -optimize+ -langversion:latest "-out:$(cygpath -w "$out")" -win32icon:src/FocusRocket.App/Assets/rocket.ico -win32manifest:setup/app.manifest
    for r in mscorlib System System.Core System.Xaml System.IO.Compression System.IO.Compression.FileSystem System.Web.Extensions WPF\\WindowsBase WPF\\PresentationCore WPF\\PresentationFramework; do echo "-r:\"$framework\\$r.dll\""; done
    for f in Nunito-SemiBold Nunito-ExtraBold PixelifySans-SemiBold; do echo "-resource:src/FocusRocket.App/Fonts/$f.ttf,$f.ttf"; done
    for f in src/FocusRocket.Core/Languages/*.json; do echo "-resource:$f,$(basename "$f")"; done
    printf '%s\n' -resource:setup/banner.png,banner.png -resource:src/FocusRocket.App/Assets/rocket.ico,rocket.ico "$@" setup/Setup.cs "$work/Version.cs"
  } > "$work/compile.rsp"
  .tools/dotnet/dotnet.exe .tools/dotnet/sdk/*/Roslyn/bincore/csc.dll -noconfig "@$work/compile.rsp"
}

compile "$app/Uninstall.exe"
( cd "$app" && /c/Windows/System32/tar.exe -a -cf ../payload.zip * )
sha256sum "$work/payload.zip" | cut -d' ' -f1 > "$work/payload.sha"
compile "publish/FocusRocketSetup-$version.exe" "-resource:$work/payload.zip,payload.zip" "-resource:$work/payload.sha,payload.sha"
echo "publish/FocusRocketSetup-$version.exe, $(( $(stat -c %s "publish/FocusRocketSetup-$version.exe") / 1048576 )) MB"
