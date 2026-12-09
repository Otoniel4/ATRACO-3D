# Sonidos para descargar de Freesound (CC0)

Requisito: solo licencia **Creative Commons 0**. En cada página de Freesound, a la derecha, debe decir «Creative Commons 0». Nada con «Attribution NonCommercial» ni «Sampling+».

Cómo buscar:
1. Entra a freesound.org con tu cuenta.
2. Busca el término y, en los filtros de la izquierda, marca **License: Creative Commons 0**.
3. Ordena por **Most downloaded** y escucha los primeros.
4. Descarga, renombra como dice la tabla y guárdalo en la carpeta indicada, dentro de `Assets/Party/Audio/`.
5. Anota en la última columna la URL de la página del sonido. Con eso los registro en `docs/LICENSES.md`.

| Archivo | Carpeta | Qué buscar | Cómo debe sonar | URL de la página |
|---|---|---|---|---|
| `disparo_pistola.wav` | `Weapons` | `pistol shot` | Un disparo seco y cercano, menos de 1 s | |
| `impacto_bala.wav` | `Impacts` | `bullet impact body` | Golpe corto en el cuerpo | |
| `atropello.wav` | `Impacts` | `body hit thud` o `car crash body` | Golpe fuerte y sordo | |
| `grito_hombre_1.wav` y `grito_hombre_2.wav` | `Voices` | `man scream` | Grito corto de susto, 1 a 2 s | |
| `grito_mujer_1.wav` y `grito_mujer_2.wav` | `Voices` | `woman scream` | Grito corto de susto, 1 a 2 s | |
| `ciudad.wav` | `Ambience` | `city ambience traffic` | Tráfico de fondo sin bocinazos fuertes, 30 s o más | |
| `gente.wav` | `Ambience` | `crowd murmur` o `people chatter` | Murmullo de gente en la calle, 30 s o más | |
| `sirena.wav` | `Police` | `police siren` | Sirena que se pueda repetir | |
| `musica_fondo.wav` u `.ogg` | `Music` | `music loop tension` o `ambient music loop` | Música instrumental tranquila, 1 min o más | |

Si un archivo viene en `.mp3` o `.flac`, déjalo así; Unity lo importa igual.

## Desde 2026-12-08: el juego ya suena sin descargar nada
Todos los sonidos se generan por código (`Scripts/Audio/ProceduralSounds.cs`). Para reemplazar uno por un archivo de esta tabla:
1. Copia el archivo a `Assets/Party/Audio/<Carpeta>/`.
2. Abre `Assets/Party/Data/Audio/Sonidos.asset` y, en la fila del sonido (por ejemplo `Gunshot`, `CityAmbience`, `ChaseMusic`), arrastra el archivo al campo **Clip**. Ajusta **Volume** si hace falta.
3. Registra el archivo en `docs/LICENSES.md`.
La sirena de la patrulla y la bocina de los autos siguen generándose en `PolicePatrolCrew` y `TrafficPanic`.
