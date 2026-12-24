# Treiber für Windows Dynamic Lighting

[English](dynamic-lighting.md) | **Deutsch**

Windows steuert nur Tastaturen, die sich als HID-*LampArray* melden. Die GMMK 3 tut das nicht. Dieser Treiber legt ein virtuelles
LampArray an und gibt die Farben an die Tastatur weiter:

```
Windows Dynamic Lighting -> virtuelles LampArray (UMDF2-Treiber) -> Direktmodus 07 10 -> LEDs
```

- 124 Lampen: 105 Tasten, das Logo und 2 x 9 Seitenlichter
- bis zu etwa 45 Bilder pro Sekunde
- nutzt nur das RAM der Tastatur, also **keine Flash-Abnutzung** und keine Änderung der Firmware
- gibt Windows die Beleuchtung frei, kehrt die Tastatur nach etwa einer Sekunde zu ihrem eigenen Profil zurück

Die Positionen sind aus dem normalen ISO-Layout berechnet. Logo und Seitenlichter liegen nur ungefähr richtig.

## Bauen

Siehe [Selbst bauen: Treiber](building_de.md#3-treiber-für-dynamic-lighting).

## Installieren (als Administrator)

```powershell
powershell -ExecutionPolicy Bypass -File helper-scripts\driver\Install-Gmmk3LampArray.ps1
```

Öffne danach *Einstellungen > Personalisierung > Dynamische Beleuchtung*.

Secure Boot und Speicherintegrität bleiben an, und der Testmodus ist nicht nötig. Das macht das Skript auf deinem PC:

1. Es erzeugt ein Zertifikat zum Signieren und signiert damit den Treiber.
2. Es trägt den öffentlichen Teil bei den vertrauenswürdigen Stammzertifikaten und Herausgebern des PCs ein.
3. Es **löscht den privaten Schlüssel**. Mit diesem Zertifikat kann danach nichts anderes mehr signiert werden.
4. Es installiert den Treiber und legt das virtuelle Gerät an.

Die intelligente App-Steuerung (Smart App Control) kann lokal signierte Treiber blockieren.

## Entfernen (als Administrator)

```powershell
powershell -ExecutionPolicy Bypass -File helper-scripts\driver\Uninstall-Gmmk3LampArray.ps1
```

Das entfernt Gerät, Treiber und Zertifikat. Mach das immer, bevor du Firmware 0004 flashst, sonst steuern zwei LampArrays dieselben
LEDs.

## Gib den fertigen Treiber nicht weiter

Das virtuelle Gerät benutzt die USB-ID `1209:0001`. Das ist die [Test-ID von pid.codes](https://pid.codes/1209/0001/): Sie ist nicht
eindeutig, nur für private Tests gedacht und darf in nichts stecken, was du weitergibst. Willst du einen fertigen Treiber
veröffentlichen, besorge dir eine eigene ID und ändere `VIRTUAL_VENDOR_ID` und `VIRTUAL_PRODUCT_ID` in `Driver.cpp`.

## Probleme

| Problem | Ursache |
|---|---|
| Logo oder Seitenlichter bleiben dunkel | Sie sind im aktiven Profil der Tastatur ausgeschaltet. Das gilt auch hier. |
| 100 % in Windows sind zu dunkel, oder alles bleibt dunkel | Windows kommt nicht über die Helligkeitsstufe der Tastatur hinaus. Stelle sie mit den Fn-Tasten auf das Maximum. [Firmware 0004](custom-firmware_de.md#helligkeit-und-dynamic-lighting) hat diese Grenze nicht. |
| Alle LEDs sind aus, egal was Windows zeigt | Vielleicht sind sie mit dem Drehregler ausgeschaltet. [Halte ihn gedrückt](custom-firmware_de.md#licht-aus-und-an-mit-dem-drehregler), um sie einzuschalten. |
| Die LEDs gehen nach einer Weile aus | Der eigene Standby der Tastatur zählt nur Tastendrücke. Stelle mit `Gmmk3Tool standby` eine längere Zeit ein. |
| Das Gerät fehlt in den Einstellungen | `Gmmk3Tool scan` muss eine Collection mit der Usage Page `0x0059` zeigen. |
