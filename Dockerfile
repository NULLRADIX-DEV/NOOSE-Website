# NOOSE-Website als Container-Image (gebaut von .github/workflows/image.yml, Betrieb: deploy/compose.yml).
# Konfiguration kommt komplett aus der Env-Datei auf dem Server, App_Data wird als Volume eingehängt.

# Gebaut wird mit SDK 11, die App zielt weiter auf net10.0 und laeuft unten auf der Runtime 10.
FROM mcr.microsoft.com/dotnet/sdk:11.0@sha256:d50f6bd1a60bcc7a16eb0ea542e5663a7ddba5308a35f106c53e5c4465873831 AS build
WORKDIR /src
# Restore erst zusammen mit allen Quellen, NICHT vorab nur mit der .csproj: Das Web-SDK entscheidet
# anhand der .razor-Dateien, ob die Blazor-Framework-Skripte (_framework/blazor.web.js) dazukommen.
# Ohne sie startet Blazor im Browser nicht (Navbar & Co. reagieren nicht).
COPY NOOSE-Website/ NOOSE-Website/
# Build-Nummer: BuildNumber.txt ist gitignored, deshalb gibt die GitHub Action sie vor (BUILD_NUMBER).
# Das csproj-Target IncrementBuildNumber zaehlt die Datei beim Build um 1 hoch und setzt Version selbst
# (ein -p:Version von aussen wird dabei ueberschrieben) -> N-1 hineinschreiben, heraus kommt 1.0.N.
# Die Nummer landet unter Einstellungen -> Status und stempelt den neuesten Changelog-Eintrag.
ARG BUILD_NUMBER=
RUN if [ -n "$BUILD_NUMBER" ]; then echo $((BUILD_NUMBER - 1)) > NOOSE-Website/BuildNumber.txt; fi \
 && dotnet publish NOOSE-Website/NOOSE-Website.csproj -c Release -o /app --nologo -r linux-x64 --self-contained false -p:PublishReadyToRun=true -p:UseAppHost=false \
 && if [ -n "$BUILD_NUMBER" ]; then grep -aq "1\.0\.$BUILD_NUMBER" /app/NOOSE-Website.dll || { echo "Version 1.0.$BUILD_NUMBER fehlt in der DLL"; exit 1; }; fi

# Pflicht-Assets im Artefakt pruefen: Blazor-Skript und die selbst gehosteten Quill-/Tabellen-Assets
# (sonst fehlt im Editor der Tabellen-Button bzw. die Lese-Ansicht bricht).
RUN test -f /app/wwwroot/_framework/blazor.web.js || { echo "Publish-Output unvollstaendig: wwwroot/_framework/blazor.web.js fehlt"; exit 1; } \
 && test -f /app/libSkiaSharp.so || { echo "Publish-Output unvollstaendig: libSkiaSharp.so fehlt"; exit 1; } \
 && for f in quill.min.js quill.snow.css table-module.js table-module.css quill-global.mjs; do \
        test -f "/app/wwwroot/lib/quill/$f" || { echo "Publish-Output unvollstaendig: wwwroot/lib/quill/$f fehlt"; exit 1; }; \
    done

FROM mcr.microsoft.com/dotnet/aspnet:10.0@sha256:482bca7e7729e4a3231f67968b91a9ae167943e8d9f1c9b3e8f4ec0216c3afeb
WORKDIR /app
COPY --from=build /app .
# www-data (33), damit die bestehenden Dateirechte von App_Data weiter passen
USER 33:33
ENTRYPOINT ["dotnet", "NOOSE-Website.dll"]
