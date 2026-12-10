# Origen de recursos de Alarma

## Capturas de la reacción y el celular — 2026-12-04

`Data/NPC/WitnessPhoneCapture.json` contiene trayectorias de mano, codo y orientación de palma recortadas de tres FBX de [Microsoft Rocketbox](https://github.com/microsoft/Microsoft-Rocketbox/tree/0943055db6ec570bcef9f2c8b41c9e5467c808f9/Assets/Animations): `m_cell_phone_textmessage.max.fbx`, `m_cell_phone_talk_01.max.fbx` y `f_cell_phone_talk_01.max.fbx`. De las dos llamadas también se extraen los movimientos de cabeza y mano libre. Licencia [MIT](https://github.com/microsoft/Microsoft-Rocketbox/blob/0943055db6ec570bcef9f2c8b41c9e5467c808f9/LICENSE.md), copyright Microsoft. Se muestrearon con Three.js y se adaptaron a las proporciones de Renderpeople en Unity.

`Data/NPC/WitnessFaceCapture.json` contiene coeficientes de expresión derivados de [CREMA-D](https://github.com/CheyneyComputerScience/CREMA-D/tree/1658cd342dff90010aa843eaeebd53610a08b1dc) de Cao et al. con [MediaPipe Face Landmarker](https://developers.google.com/edge/mediapipe/solutions/vision/face_landmarker). Los archivos especifican las tomas y su huella. La base usa [ODbL 1.0](https://opendatacommons.org/licenses/odbl/1-0/) y su contenido usa [DbCL 1.0](https://opendatacommons.org/licenses/dbcl/1-0/). Se publica la tabla derivada con la atribución y ODbL 1.0. Los vídeos originales se usan localmente para extraer los movimientos y no forman parte del juego. Recetas reproducibles en `Assets/Party/Tools~/WitnessMocap`.

La llamada usa dos fragmentos de actuación de CREMA-D, `1001_IEO_FEA_MD.flv` y `1001_IEO_NEU_XX.flv`, con una pausa de escucha. Las tablas incluyen apertura de la mandíbula, labios, cejas, mirada y parpadeo.

## Protagonistas Microsoft Rocketbox — 2026-12-04

El ladrón (`Male_Adult_04`), el hacker (`Male_Adult_12`), la distractora (`Female_Adult_09`) y el músculo (`Male_Adult_11`) usan mallas vestidas, esqueletos y mapas de color, normales y opacidad de [Microsoft Rocketbox](https://github.com/microsoft/Microsoft-Rocketbox/tree/0943055db6ec570bcef9f2c8b41c9e5467c808f9). Autor Microsoft, 2020. Licencia [MIT](https://github.com/microsoft/Microsoft-Rocketbox/blob/0943055db6ec570bcef9f2c8b41c9e5467c808f9/LICENSE.md). La copia íntegra de la licencia acompaña los FBX en `Art/Characters/Rocketbox/LICENSE-Microsoft-Rocketbox.txt`. Para Alarma se ajustó la jerarquía y se horneó la pose T en Blender, se redujeron los mapas a 1.024 × 1.024 y se asignaron materiales URP. Las variantes de ropa de `Art/Characters/Rocketbox/Tintes` son mapas de color de esos mismos avatares con la prenda principal teñida por `Art/BlenderScripts/build_outfit_dyes.py` (obra derivada permitida por la licencia MIT). Los cuatro esqueletos sin mallas en `Art/Characters/PlayerAnimationDrivers` conservan los clips ya registrados de la base Quaternius. La locomoción visible comparte la marcha UAL y la carrera Mixamo local documentadas abajo.

## Eric, Claudia y Carla, muestra Renderpeople — 2026-12-02

`rp_eric_rigged_001`, `rp_claudia_rigged_002` y `rp_carla_rigged_001` son modelos escaneados de Renderpeople GmbH. Descargar la edición **Rigged People → Unity** desde la [página oficial](https://renderpeople.com/free-3d-people/). Se usan como civiles con sus FBX, avatares Humanoid, mapas de color y normales. Desde el 2026-12-06 policías y guardias de seguridad son solo hombres: todos usan el cuerpo de Eric (Alain). El uniforme y los accesorios 3D se generan en Unity para Alarma. Las variantes de color se generan con las máscaras del paquete y el script `Art/Characters/Wardrobe~/build_renderpeople_wardrobe.py`, con la opción `--uniforms` para los dos cuerpos de servicio. Los [términos de Renderpeople](https://renderpeople.com/general-terms-and-conditions/) permiten el uso en videojuegos y restringen la redistribución del material fuente. Los archivos originales y las texturas derivadas se guardan en `Assets/Party/Generated/RenderpeoplePilot`, excluido del repositorio público.

La opción `--businesses` del mismo script genera los atlas de las ocho variantes civiles añadidas y los uniformes de los negocios a partir del catálogo `Art/Characters/Wardrobe~/wardrobe.json`. Las gorras, gorros, lentes, cofias y credenciales se ajustan al esqueleto en Unity. Los delantales reutilizan la malla original de Alarma de `Art/City/Shops/RestaurantInteriors/DelantalComida.fbx`.

## Civil Bomber — 2026-11-26

Malla base «Midnight Courier» generada con [Meshy 6 Lite](https://docs.meshy.ai/en/webapp/image-to-3d) a partir de la lámina propia de Alarma. Descarga `Meshy-AI-Midnight-Courier-20261126-generate.fbx`. Licencia [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) según las [condiciones del plan gratuito de Meshy](https://help.meshy.ai/en/articles/15696428-what-is-included-on-the-free-plan).

Alarma adaptó la escala, las proporciones, las manos, la topología, los pesos y las UV en Blender. Los tres mapas PBR son propios. El esqueleto y los clips siguen siendo los del elenco documentado abajo. Crédito en el menú de pausa.

La revisión artística previa al rig usa el mismo «Midnight Courier» con mapas PBR generados en Meshy a partir de la referencia de Alarma. Se conserva la forma del original. Alarma añadió tres capas de color en Mixos Paint para piel, ojos y chaqueta. El GLB de base y el proyecto editable de Mixos están en `Art/BlenderScripts/MeshyCivil~/RevisionPBR_SinRig/`.

## Personajes V2 — 2026-10-31

Referencias: 14 láminas aportadas por Alain desde su carpeta `NPC_referencias`; el LEEME original indica que se generaron con la herramienta integrada de imágenes. Se conservan como referencias, no como texturas del juego.

Geometría y materiales: creados en Blender con scripts bpy propios (`npc_v2.py`); sin descargar modelos ni texturas. No se han incorporado rigs ni clips de Mixamo. Cuando Alain los descargue, registrar aquí los archivos, la fecha, el origen y las condiciones aplicables.

Máscaras de atraco (`Art/Masks/Mask_*.fbx`): modeladas con bpy propio en `Art/BlenderScripts/build_masks.py`, sin modelos ni texturas externos.

Herramienta de conexión: [mcp-for-blender](https://github.com/ahujasid/mcp-for-blender), MIT; herramienta de producción, no asset del juego. Integraciones de bibliotecas y generadores externos desactivadas.


## Blockout Blender 4.x — 2026-10-31

Geometría y materiales generados con bpy propio; sin modelos ni texturas descargados. Referencias: recortes de la lámina 02_civil_mujer.png aportada por Alain. Rig propio con Bone Heat y reparación automática de pesos mediante Data Transfer; sin clips ni archivos de Mixamo. Blender 4.5.15 portable se obtuvo del repositorio oficial y se comprobó el SHA-256; es una herramienta de producción y no un recurso del juego.

## Elenco low poly — 2026-11-01

18 personajes (17 nuevos y una mujer aprobada) construidos con bpy propio a partir de nuestra base. Materiales planos y accesorios geométricos propios. Vestuario guiado por las láminas aportadas por Alain. Sin modelos ni texturas descargados; sin recursos, rigs ni clips de Mixamo incorporados. Scripts y procedencia en Art/BlenderScripts/LowPolyCast~/README.md. Blender 4.5.15 portable ya verificado se utilizó para generar y comprobar FBX; Blender conectado para revisar el viewport. Las integraciones de bibliotecas y generadores externos siguen sin usarse. Las tipografías del README no se exportan como assets del juego; los rótulos de la galería 3D usan la fuente incluida en Blender y las hojas de revisión usan Arial instalada localmente.

## Toñito Gym R1 — 2026-11-01

Corrección geométrica y de pesos con bpy propio sobre nuestras bases. Fuentes y procedencia en Art/BlenderScripts/TonitoGymR1~/README.md. Sin modelos, texturas ni clips externos. No se incorporó Mixamo. Capturas y hojas de comparación son renders del modelo propio; Arial instalada localmente solo se usa en los rótulos de revisión.

## Revisión de piernas R2 — 2026-11-01

Correcciones de geometría y pesos con bpy propio sobre el elenco anterior. Sin modelos, texturas ni animaciones externos; no se incorporó Mixamo. Fuentes y procedencia en Art/BlenderScripts/RigLegsR2~/README.md. Diagramas de articulaciones derivados de sus posiciones reales. Arial instalada localmente se usa solo en hojas de revisión.

## Piernas del elenco R3 — 2026-11-01

Corrección de geometría y pesos mediante bpy propio sobre el elenco R2. Sin modelos, texturas ni clips externos; no se incorporó Mixamo. Fuentes y procedencia en Art/BlenderScripts/CastLegsR3~/README.md. Renders, capturas y comparaciones del modelo propio; Arial instalada localmente se usa solo en hojas de revisión.


## Mapa low poly de 4 × 4 km — 2026-11-01

Ciudad, piezas modulares y paleta creadas con bpy propio. Interiores, coches y figuras de escala reutilizan nuestra biblioteca y elenco R3. Sin modelos, texturas ni clips externos. Imagen generated-image-1793470363247-canvus-ai.png aportada por Alain, conservada solo como referencia de composición; no se usa como textura. Rótulos 3D con la fuente incluida en Blender y láminas con Arial instalada localmente. Fuentes y procedencia: Art/BlenderScripts/Map4Km~/README.md.


## Ciudad moderna R2 — 2026-11-01

Arquitectura, vegetación y equipamiento de la revisión creados con bpy propio. Terreno, trazado, coches y figuras reutilizan nuestras entregas anteriores. Sin modelos ni texturas descargados. Cielo procedural nativo de Blender; fuente incluida para los rótulos 3D. Arial instalada localmente solo para hojas de revisión. La referencia aportada por Alain guía la composición y no se usa como textura. Sin Mixamo en esta entrega. Fuentes: Art/BlenderScripts/Map4KmModernR2~/README.md.

## Árboles y viento R3 — 2026-11-01

Seis especies, ramas, hojas, paleta y movimiento procedural creados con bpy y shader HLSL propios. El mapa base es nuestra ciudad moderna R2. Sin modelos, texturas ni clips descargados; sin Mixamo. Blender 4.5.15 portable ya verificado se usa para generar, reimportar y revisar; FFmpeg/FFprobe instalados localmente codifican y comprueban el vídeo. Arial local solo se usa en la hoja de revisión. Fuentes, captura y procedencia en Art/BlenderScripts/TreesWindR3~/README.md. La entrega no incorpora ejecutables de herramientas.

## Jardineras y pasto R4 — 2026-11-01

Arbustos de hojas individuales, flores, macetas, bordes, briznas y colores creados con bpy propio. El mapa y arbolado base son nuestras revisiones R2/R3. Viento Geometry Nodes y shader reutilizan nuestra fórmula R3; sin modelos, texturas ni clips descargados y sin Mixamo. FFmpeg/FFprobe locales codifican y comprueban el vídeo. Fuentes y procedencia: Art/BlenderScripts/PlantersGrassR4~/README.md. No se incluyen ejecutables de herramientas.

## Ciudad viva R5 — 2026-11-02

32 piezas y 50 clips propios generados con bpy. Los diez civiles reutilizan nuestras mallas/pesos R3; el mapa reutiliza R4 y conserva vegetación y máscaras. Sin modelos, texturas, animaciones ni sonidos descargados; sin Mixamo. Rótulos geométricos con fuente incluida en Blender. FFmpeg/FFprobe codifican y verifican medios; .NET compila comprobaciones contra DLL de Unity instaladas, sin redistribuir esas DLL ni ejecutables. Shader de viento propio reutilizado de R3. Fuentes: Art/BlenderScripts/CityLifeR5~/README.md.

## Ciudad: manos y compras R6 — 2026-11-02

Palmas, dedos, rig ampliado, 90 clips propios, cinco productos y tres expositores creados mediante bpy sobre nuestros modelos R3/R5. Se reutilizan 32 piezas propias e interiores/vegetación R4/R5. Sin modelos, texturas, animaciones o sonidos descargados. Rótulos geométricos con fuente incluida en Blender. Pillow compone el resumen y las etiquetas con Arial instalada localmente; no se redistribuye la fuente. FFmpeg/FFprobe codifican/verifican medios. .NET compila contra DLL de Unity instaladas, que no se redistribuyen. Fuentes y comprobaciones: Art/BlenderScripts/CityLifeR6~.

## Prueba integrada R7 — 2026-11-02

Ciudad R6 propia repartida en 263 partes y nueve exportaciones de puerta, conservando mallas, materiales y máscaras. Controles, cámara, carga por distancia, catálogo e interfaz C# propios. Sin modelos, texturas, animaciones ni sonidos descargados. Blender 4.5.15 exporta y reimporta; .NET compila contra DLL de Unity instaladas, que no se redistribuyen. Fuentes y guía: Art/BlenderScripts/PlaytestR7~ y docs/Prueba-Completa-R7.md.

## Correcciones de prueba R8 — 2026-11-02

Clips de carrera, puertas, correas de bolsa, plano de ciudad y código propios; se conservan los modelos y materiales propios de R6/R7. Sin modelos, texturas ni animaciones descargados. Blender 4.5.15 portable exporta y reimporta; las capturas de revisión son renders Blender. Fuentes en Art/BlenderScripts/PlaytestR8~. Las DLL de Unity se utilizan localmente para comprobar compilación, sin redistribuirlas.

## Ciudad y correcciones R9 — 2026-11-02

Geometría de barrio comercial/escondite, productos, puertas, plano, clips de carrera y código generados para Alarma con bpy y C# propios. Conserva y recorta ciudad, personajes y vegetación propios de revisiones anteriores. Sin modelos, texturas ni animaciones descargados. Blender 4.5.15 portable para construir, exportar, reimportar y renderizar; renders no proceden de Unity. Recetas y evidencia en Art/BlenderScripts/PlaytestR9~. Las DLL instaladas de Unity se utilizan para compilación local y no se redistribuyen.

## Seguridad y policía sobre Quaternius UBC — 2026-11-03

Cuerpos base, ojos, cejas y peinados: [Universal Base Characters (Standard)](https://quaternius.com/packs/universalbasecharacters.html) de Quaternius, CC0 1.0 (dominio público), según `License_Standard.txt` del paquete. Descargado por Alain el 2026-11-03 en `Art/ThirdParty~/Quaternius_UBC/`; el crédito no es obligatorio. Se usan el cuerpo Superhero hombre y el peinado Buzzed (seguridad y policía son solo hombres); no se usan sus texturas.

Uniformes, botas, cinturón, gorra, radio, porra, funda y rótulos: bpy propio (`Art/BlenderScripts/SecurityUBC~/build_security.py`), guiados por las láminas 11 a 14 aportadas por Alain. Colores planos. Sin Mixamo. Los rótulos usan la fuente incluida en Blender.

## Elenco low-poly modular — 2026-11-03

Cuerpos, ropa base, peinados y animaciones: [Ultimate Modular Men](https://quaternius.com/packs/ultimatemodularcharacters.html) y [Ultimate Modular Women](https://quaternius.com/packs/ultimatemodularwomen.html) de Quaternius, CC0 1.0 según el `License.txt` de cada paquete. Descargados por Alain el 2026-11-03 en `Art/ThirdParty~/Quaternius_Modular/`; el crédito no es obligatorio. Se combinan piezas (cabeza, torso, piernas y pies) y se recolorean con colores planos.

Accesorios propios con bpy (`Art/BlenderScripts/ModularCast~/build_cast.py`): cinturón, radio, porra, funda con empuñadura, gorra, charreteras y rótulos (fuente incluida en Blender). Sin Mixamo. Sustituye a la versión sobre Universal Base Characters para que todo el elenco comparta un estilo.

## Retirada de Universal Base Characters — 2026-11-03

El pack Universal Base Characters y los personajes construidos sobre él ya no se usan: todo el elenco sale de los packs modulares. Se movieron fuera del proyecto, a `C:\Users\Alain\Atraco3D_Retirado\2026-11-03\`. Del pack modular solo se conservan los `.blend` maestros, el `License.txt` y la vista previa; el resto de formatos se puede volver a descargar.

## Mapa de la ciudad e iconos — 2026-11-03

`Art/UI/Map/mapa_base.png`, los iconos de `Art/UI/Map/Icons/` y `plano_ciudad.png` se dibujan con `City25~/city_plan.py`. Los glifos de los iconos salen de Noto Emoji y los textos de Inter, ambas fuentes con licencia SIL Open Font License 1.1, tomadas de la instalación de Blender. No se usan fuentes de Windows en recursos del juego. Dentro del juego, toda la interfaz usa Inter (SIL OFL 1.1) en `Art/UI/Resources/Fuentes/Inter-Regular.ttf` e `Inter-Bold.ttf`, convertidas con fontTools desde `Inter.woff2` de Blender 5.2; el panel `Art/UI/Resources/Interfaz/PanelRedondo.png` se dibuja con PIL.

## Clips de uso de objetos — 2026-11-05

`Art/Characters/Animations/Alarma_ItemActions_Men.fbx` y `_Women.fbx` contienen solo el esqueleto de los packs Ultimate Modular Men y Women de Quaternius (CC0 1.0, ver arriba) y 12 clips propios: once acciones y el clip de referencia «Reposo». Los clips se animan con bpy en `Art/BlenderScripts/build_action_clips.py` a partir de `Data/Items/item_actions.json` y parten del primer cuadro del clip `Idle_Neutral` del mismo pack. No se usan clips de Mixamo ni de otras bibliotecas. La Universal Animation Library de Quaternius (CC0) queda como fuente posible: si Alain la descarga, se registra aquí antes de usarla.

## Clips de reacción de los civiles — 2026-11-06

`Art/Characters/Animations/Alarma_NpcReactions_Men.fbx` y `_Women.fbx` contienen solo el esqueleto de los packs Ultimate Modular de Quaternius (CC0 1.0) y cinco clips propios animados con bpy en `Art/BlenderScripts/build_npc_reaction_clips.py`: suplicar, rendirse, amarrado y levantarse boca arriba y boca abajo. La caída se calcula con la física de Unity (ragdoll) y no usa clips. Sin Mixamo ni bibliotecas externas.

## Universal Animation Library de Quaternius — 2026-11-09

[Universal Animation Library (Standard, v3.0)](https://quaternius.itch.io/universal-animation-library) de Quaternius, CC0 1.0 (dominio público) según el `License.txt` del paquete; el crédito no es obligatorio. Descargado el 2026-11-09 con autorización de Alain desde itch.io («Universal Animation Library[Standard].zip», 15 MB, versión gratuita) en `Art/ThirdParty~/Quaternius_UAL/`. Trae 43 clips sobre un esqueleto humanoide universal (`UAL1_Standard.fbx`), distinto del esqueleto de los packs Ultimate Modular del elenco: para usarlos hay que pasarlos a ese esqueleto en Blender. `Art/BlenderScripts/retarget_ual_clips.py` pasa 12 de sus clips (reposo, conversar, caminar, caminar formal, trotar, correr, agachado quieto y caminando, sentarse, sentado, sentado conversando y pararse) al esqueleto del elenco y los exporta en `Art/Characters/Animations/Alarma_Locomotion_Men.fbx` y `_Women.fbx` (solo esqueleto y clips; obra derivada de material CC0). Alain aprobó las capturas el 2026-11-09; reposo, caminar, trotar y correr se usan en la locomoción de peatones, clientes, jugador, guardias de puesto y dobles de reacción. El 2026-12-07 se sumaron dos clips más de la misma biblioteca para los autos: `Interact` («AbrirPuerta») y `Driving_Loop` («Manejar»); con «Sentarse» y «Pararse» forman la capa Vehículo del jugador (14 clips en total). Alain aprobó sus capturas el 2026-12-07. El 2026-12-08 se sumaron los clips de pelea `Punch_Jab` («PunoJab» y su primer cuadro como «Guardia»), `Punch_Cross` («PunoCross»), `Hit_Chest` («GolpePecho») y `Hit_Head` («GolpeCabeza») para las capas Combate y Agachado del jugador; `Art/BlenderScripts/export_ual_fight.py` exporta además esos cuatro clips con el esqueleto UAL sin mallas en `Art/Characters/Animations/Alarma_Pelea_UAL.fbx` (obra derivada de material CC0), que Unity importa como Humanoid para hornear las reacciones de pelea de los civiles. Aprobación de capturas pendiente.

## Celular de los NPC y clips de celular y arresto — 2026-11-10

`Art/Props/Prop_NpcPhone.fbx` es un modelo propio hecho con bpy (`Art/BlenderScripts/build_npc_phone.py`, 800 triángulos, colores planos, sin texturas ni bibliotecas externas). Los clips nuevos `Grabar` (rehecho), `Llamar` y `Esposar` son propios, animados con bpy en `build_npc_reaction_clips.py` sobre el esqueleto de los packs Ultimate Modular de Quaternius (CC0 1.0). El agente usa además `Idle_Gun_Pointing` del mismo pack. Sin Mixamo.

## Poses de dedos para sujetar objetos — 2026-11-11

`Art/Characters/Animations/hand_poses.json` (cinco poses: Cilindro, Caja, Pinza, Plano, Asa) es propio. Lo genera `Art/BlenderScripts/build_hand_poses.py` con bpy sobre la mano de los modelos del elenco, cerrando cada articulación contra un objeto de prueba; no usa clips, modelos ni bibliotecas externas. Capturas: `docs/Capturas/Manos/`.

## Civil de evaluación en Character Creator 5.2 — 2026-11-27

Prueba local con la base Outfits Caleb, los recursos Country Style y Punk Leather Jacket y la marcha Walk_M de Reallusion. El proyecto editable, FBX, mapas y capturas se guardan en `Assets/Party/Generated/CC5Review`, excluidos de Git. El ensayo usa los recursos de la versión de prueba para evaluación. [Character Creator 5 Trial](https://www.reallusion.com/character-creator/download.html).

La prueba del CC5 en la ciudad usa un ciclo de la marcha Walk_M de Reallusion. `Art/BlenderScripts/build_cc5_player_locomotion.py` guarda las muestras de reposo y carrera propios del CC5 en `Civil_CC5_Poses.json`, dentro de la carpeta local de evaluación.

`Art/BlenderScripts/fit_cc5_clothes.py` guarda en `Civil_CC5_Prendas.json` un ajuste de separación entre la chaqueta, la camiseta y la piel de la misma exportación local.

El 30 de noviembre de 2026, Alain aportó `X Bot@Running.fbx` desde Adobe Mixamo. El clip Running se guarda localmente como `Assets/Party/Generated/CC5Review/Carrera_Mixamo.fbx` y se aplica al rig Humanoid del CC5. Adobe permite usar sus animaciones en videojuegos sin regalías. [Preguntas frecuentes de Mixamo](https://helpx.adobe.com/creative-cloud/faq/mixamo-faq.html)

El comprador de gorro de la prueba local deriva de la malla vestida de Caleb. Comparte los mapas PBR de F1, lleva un gorro propio y utiliza el esqueleto de NPC01 de Quaternius para los gestos de comercio y la carrera de Mixamo. La piel y la carrera se guardan en un FBX en la misma carpeta de evaluación excluida de Git.

La compradora NPC02 usa la plantilla vestida CC4 Camila 1 instalada con Character Creator y sus propios mapas de piel, pelo, camiseta, shorts y zapatillas. La exportación de origen, la adaptación al esqueleto femenino de Quaternius y los mapas quedan en la carpeta local de evaluación CC5Review.

## Marcha humanoide horneada en el repositorio — 2026-12-08

`Art/Characters/Locomotion/LocomocionHumanoid.json` guarda rotaciones de huesos muestreadas (no mallas ni FBX) con `Art/BlenderScripts/bake_renderpeople_locomotion.py`: marcha de Quaternius Universal Animation Library (CC0) y carrera de Mixamo (Adobe; uso en juegos permitido, sin redistribuir los FBX originales, que siguen fuera de Git). No contiene datos de Renderpeople. Desde el 2026-12-09 la marcha muestreada es `Standard Walk` de Mixamo (ver abajo); si falta ese FBX local, el script usa `Walk_Formal_Loop` de UAL (CC0). Antes estaba en `Generated/RenderpeoplePilot`, fuera de Git; se movió para que el proyecto clonado pueda construir la ciudad.

## Elenco de la ciudad Microsoft Rocketbox — 2026-12-08

Civiles, policías y guardias dejan de usar Renderpeople: su licencia no permite publicar los modelos y el repositorio es público. Ahora son avatares de [Microsoft Rocketbox](https://github.com/microsoft/Microsoft-Rocketbox) (autor Microsoft, 2020, licencia [MIT](https://github.com/microsoft/Microsoft-Rocketbox/blob/master/LICENSE.md), copia en `Art/Characters/Rocketbox/LICENSE-Microsoft-Rocketbox.txt`), descargados por Claude con autorización de Alain el 2026-12-08:
- Civiles: `Female_Adult_01`, `02`, `03`, `08`, `15`, `17` y `Male_Adult_01`, `03`, `05`, `08`, `16`, `17`.
- Policías: `Police_Male_03` (patrulla) y `Police_Male_06` (táctico). Guardia: `Security_Male_01`.

`Art/BlenderScripts/prepare_rocketbox_cast.py` pone la pose T y la jerarquía Humanoid, corrige el nombre del material «equpiment» y reduce los mapas TGA originales a PNG de 1.024. Los TGA originales quedan en `Art/ThirdParty~/Rocketbox_src/`, fuera de Git. Los modelos de Renderpeople ya no se usan en el juego.

## Sonidos sintetizados — 2026-12-08
Todos los sonidos del juego (disparos, alarma, caja, pasos, interfaz, fondo de ciudad, música de persecución, motor) se generan por código en `Assets/Party/Scripts/Audio/ProceduralSounds.cs`. Son obra del proyecto: no hay archivos de terceros ni licencias que registrar. Si se reemplaza alguno por un archivo descargado (banco `Data/Audio/Sonidos.asset`), se anota aquí.

El 9 de diciembre de 2026 se descargó desde Adobe Mixamo, con la cuenta de Alain, la animación **Standard Walk** (personaje X Bot, FBX binario, sin piel, 30 fps, sin reducción de claves). Se guarda localmente como `Assets/Party/Generated/CC5Review/Caminata_Mixamo.fbx`, fuera de Git (los términos de Adobe prohíben redistribuir los FBX sueltos). `bake_renderpeople_locomotion.py` la muestrea y reemplaza la marcha UAL en `LocomocionHumanoid.json` (solo rotaciones de huesos), compartida por protagonistas y civiles. Adobe permite usar las animaciones de Mixamo en videojuegos sin regalías.

El mismo 9 de diciembre de 2026 se descargaron desde Adobe Mixamo, con la cuenta de Alain (personaje X Bot, FBX binario, sin piel, 30 fps, sin reducción): **Running** (`Generated/CC5Review/Carrera_Mixamo.fbx`, reemplaza la carrera anterior) y, en `Generated/CC5Review/Mixamo/`, Male Boxing Idle (`Pelea_Guardia`), Punching / Jab Punch (`Pelea_Jab`), Cross Punch (`Pelea_Cross`), Hook Punch (`Pelea_Hook`), Hit To Body (`Pelea_GolpeCuerpo`), Light Hit To Head (`Pelea_GolpeCabeza`), Pistol Idle / Ready Alert Two Hand Pistol Grip (`Pistola_Lista`), Pistol Idle / Idle With Aimed Pistol (`Pistola_Apuntar`), Rifle Idle (`Rifle_Quieto`) y Rifle Aiming Idle (`Rifle_Apuntar`). Todo queda fuera de Git (prohibido redistribuir los FBX sueltos). `retarget_ual_clips.py` los pasa al esqueleto de los protagonistas dentro de `Alarma_Locomotion_Men/Women.fbx` (capas Combate y Armas) y `UalFightClips.cs` los muestrea para los civiles; si faltan, se usan los clips UAL (CC0). Adobe permite usar las animaciones de Mixamo en videojuegos sin regalías.

El 9 de diciembre de 2026 (segunda tanda de armas) se descargaron desde Adobe Mixamo, con la cuenta de Alain (X Bot, FBX binario, sin piel, 30 fps, sin reducción), en `Generated/CC5Review/Mixamo/`: Pistol Aim To Holster Idle (`Pistola_AFunda`, de ahí sale la pose de pistola baja con una mano), Drawing Gun From Lower Back (`Pistola_Sacar`), Gun Reload While Walking (`Pistola_Recarga`), Reloading Rifle While Standing (`Rifle_Recarga`) y Rifle Pull Out (`Rifle_Sacar`). Reemplazan a Ready Alert Two Hand Pistol Grip (`Pistola_Lista`, retirado). Fuera de Git (prohibido redistribuir los FBX sueltos); `retarget_ual_clips.py` los pasa a `Alarma_Locomotion_Men/Women.fbx`. Adobe permite usar las animaciones de Mixamo en videojuegos sin regalías.
