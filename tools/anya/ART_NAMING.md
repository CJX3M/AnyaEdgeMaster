# Anya: nombres de las piezas y vistas

Las piezas están en `Assets/Resources/Anya/Parts/`. La vista base es **de perfil, mirando a la derecha**, y su archivo no lleva sufijo (`torso.png`). `cerca` es el lado de la espada (derecho) y `lejos` es el otro.

## Vistas

| Vista | Sufijo | Ejemplo |
|---|---|---|
| Perfil (base) | ninguno | `torso.png` |
| Frente | `__front` | `torso__front.png` |
| 3/4 de frente | `__front34` | `torso__front34.png` |
| 3/4 de espaldas | `__back34` | `torso__back34.png` |
| Espalda | `__back` | `torso__back.png` |

- Si a una pieza le falta una vista, se queda con la de perfil. Se pueden agregar poco a poco.
- Si la imagen tiene el mismo lienzo y el mismo punto de unión que la de perfil, basta con copiarla a la carpeta.
- Si tiene otro tamaño, se agrega su colocación en `views` de `anya_rig.json`: `{"part":"torso","view":"front34","x":0,"y":0,"angle":0,"sx":0.37,"sy":0.37,"px":0.5,"py":0.1,"w":120,"h":200}`.
- Si en esa vista los hombros, el cuello o las caderas van en otro sitio, se indica en `viewBones`: `{"bone":"armN","view":"front34","x":48,"y":-20}`. Se aplica cuando el `torso` muestra esa vista.
- `views`, `viewOrders` y `viewBones` los escribe `build_painted.py` desde sus tablas `VIEWS`, `VIEW_ORDER` y `VIEW_JOINTS`; los cambios se hacen ahí.
- Las piernas (`muslo`) van siempre encima de las botas, y la rodillera encima de las dos.
- En 3/4 de espaldas (`back34`) las rodilleras van debajo de piernas y botas, y el brazo izquierdo encima del torso y el cinturón. La hombrera es una pieza aparte (`hombrera__back34`) para que tape el hombro.
- El orden de dibujado por vista va en `viewOrders`: `{"part":"sword","view":"back34","order":10}`.

## Piezas

`cabeza` (sin pelo), `cabello_frente`, `cabello_atras`, `tiara`, `torso`, `cinturon`, `falda`, `sobrefalda_cerca`, `sobrefalda_lejos`, `espada`, `vaina_con_espada`, `vaina_vacia`, y con `_cerca` y `_lejos`: `brazo` (hombro a codo), `antebrazo`, `mano_abierta`, `muslo`, `rodillera`, `bota` (rodilla a tobillo), `pie`. Además, `mano_agarre_cerca` (la mano derecha con la espada) y `mano_puno_lejos` (el puño izquierdo).

## Qué vistas hay ya

- Perfil: completa.
- 3/4 de frente (`__front34`): completa, salvo puños, espada, vaina y el brazo derecho (`brazo_cerca`), que usan la imagen de perfil. La hombrera va pintada dentro de `brazo_lejos__front34`.
- 3/4 de espaldas (`__back34`): completa. La hombrera va pintada dentro de `torso__back34`; el antebrazo, el brazo derecho y la espada usan la imagen de perfil, y `cabello_frente__back34` es una imagen vacía porque el flequillo no se ve por detrás.
- Frente y espalda rectas: todavía no están en el juego.

Para verlas en Unity: `Squire > Build Move Lab` y los botones `View` y `Face`.

## Modos ciudad y combate

La velocidad en ciudad es `cityMoveSpeed` en `PlayerController` (1.5; en combate se usa `moveSpeed`). El paso se acelera o frena solo para que los pies no patinen, gracias a `stride` del clip `Walk`.

Cada pieza de `anya_rig.json` puede llevar `"mode": "city"` o `"combat"` (vacío = siempre visible). `AnyaRig` entra en combate cuando hay un enemigo vivo a menos de `combatRange`, al atacar o al recibir un golpe, y vuelve al modo ciudad `combatLinger` segundos después. Clips: `Idle` y `Walk` en ciudad, `CombatIdle` y `CombatWalk` en combate. Con más de 2 de velocidad se usa `CombatRun` (función `combat_run` de `build_painted.py`), cuyo ritmo sigue la velocidad real por su `stride`.

## Cambio de vista en una animación (`swaps` en `anya_anim.json`)

```json
"swaps": [
  {"phase": "Active",   "t": 0.4, "view": "front34"},
  {"phase": "Recovery", "t": 0.0, "view": "back34"},
  {"phase": "Recovery", "t": 0.7, "view": "side", "only": ["torso"]}
]
```

- `phase`: Startup, Active o Recovery. `t`: progreso 0..1 dentro de esa fase. En clips, `t` son segundos y no lleva `phase`.
- `only` (opcional): nombres de las piezas que cambian. Si falta, cambian todas.

## Expresiones en las animaciones (`faces` en `anya_anim.json`)

Imágenes: `cabeza__<cara>.png` (perfil) y `cabeza__front34__<cara>.png`, con el mismo lienzo que la cabeza de esa vista. Hay cuatro: `grito`, `esfuerzo`, `dolor` y `desmayo`. La lista está en `faceNames` de `anya_rig.json`.

- Todos los ataques usan `moveFaces`: `esfuerzo` al preparar, `grito` al golpear, `esfuerzo` y cara normal al recuperarse.
- Un ataque puede llevar las suyas: `"faces": [{"phase":"Active","t":0,"face":"grito"}]`. Cara vacía = normal.
- `Hurt` y `Stunned` usan `dolor`. `Death` pasa de `dolor` a `desmayo` en el segundo 0.5.
- Los valores se cambian en `CLIP_FACES` y `MOVE_FACES` de `build_painted.py`.

## Ataques por keyframes (`keys` en `anya_anim.json`)

Un ataque puede tener los keyframes que haga falta en lugar de `windup` y `strike`. Va de la pose en que estaba a cada keyframe y termina en la postura de salida del movimiento.

```json
"keys": [
  {"phase":"Startup","t":0.9,"pose":"basico_1","view":"front34","face":"esfuerzo","plant":"footN"},
  {"phase":"Active","t":0.45,"pose":"basico_2","view":"","face":"grito","ease":"in","plant":"footN"},
  {"phase":"Recovery","t":0.1,"pose":"basico_3","view":"back34","plant":"footN","blade":0.55,"tip":"lejos","armBehind":true}
]
```

- `headView`: vista de la cabeza cuando no es la del cuerpo (por ejemplo, cabeza de perfil con torso 3/4).
- `view` y `face`: dibujo del cuerpo y expresión en ese keyframe (vista vacía = perfil). Cambian a mitad del camino.
- `plant`: pie que no se mueve del suelo hasta llegar a ese keyframe (`footN` derecho, `footF` izquierdo). El personaje avanza lo que marque ese pie y **se queda donde termina**. Sustituye a `stepForward`.
- `blade`: largo con que se ve la espada (1 = entera, 0.3 = casi de punta). `tip`: `cerca` si la punta viene hacia la cámara, `lejos` si se aleja. Las imágenes `espada__z_cerca` y `espada__z_lejos` las hace `build_swords.py`.
- `armBehind`: el brazo de la espada pasa por detrás del cuerpo. `headFront`: la cabeza se dibuja delante de ese brazo.
- `sideParts`: piezas que se quedan de perfil en ese keyframe aunque el cuerpo esté en 3/4 (por ejemplo, la pierna que apunta hacia adelante).
- `line` (en el movimiento): estocada; la punta deja una línea recta en vez de un arco.
- `raw`: los huesos giran según los números tal cual, para que la espada dé la vuelta por el lado correcto.
- Un keyframe en `Recovery` 1.0 sustituye a la postura de salida.
- `ease`: `in`, `out`, `linear` o vacío (suave).

**Guardia:** `guard` en `anya_anim.json` (`GUARD_KEY` en `build_painted.py`) dice con qué vista se dibuja la postura de combate. Los ataques con keyframes salen de ella y terminan en `combat_idle_a`, la pose en que empieza la espera.

**Peso del cuerpo:** las caminatas y las esperas salen de `city_walk`, `city_idle`, `combat_walk` y `combat_idle` en `build_painted.py`. `off` mueve hombros, cuello y caderas de su sitio (en el JSON, `x` e `y` de cada hueso), para que el torso gire en contra de la cadera. Lo que cuelga de otra pieza llega un poco después.

**Combo:** `chainFrame` en el `MoveData` del ataque es el frame de la recuperación en que entra el siguiente golpe, si ya se pidió (en SlashDown, el 6: el final del golpe, vista `back34`). El siguiente ataque arranca con la pose, la vista y la espada de ese keyframe. Si no se pidió a tiempo, Anya termina la recuperación y el combo vuelve a empezar. Con -1 el siguiente golpe espera a que acabe la recuperación. Un toque que llega tarde se guarda `lateAttackFrames` (20 frames) y empieza el combo de nuevo al volver a la guardia.

**Impacto:** `hitFrame` en el `MoveData` es el frame activo en que el golpe pega. Tiene que coincidir con el momento en que la espada llega al enemigo; si se cambian los tiempos de los keyframes, hay que revisarlo.

Por ahora el combo de la escena Arena tiene SlashDown, SlashHorizontal (`slash_horizontal.json`) y Pierce (`estocada.json`), cada uno sale del final del anterior (`after` en ese archivo solo sirve para dibujarlo así). Los demás ataques de espada siguen en `Assets/Data/Moves`; se vuelven a poner en `ComboLoadout` cuando tengan su animación.

`python tools/anya/preview_attack.py tools/anya/ataques/ataque_sencillo.json salida` dibuja un ataque en PNG y GIF sin abrir Unity. Con `--install` en lugar de `salida` lo pone en el juego, y sobrescribe lo que se haya cambiado de ese ataque en Move Lab.

## Ropa con física (`cloths` en `anya_rig.json`)

La falda y las dos sobrefaldas se dibujan como una malla que se dobla. `ClothSim.cs` mueve 18 puntos por pieza: cada uno vuelve hacia su sitio en el dibujo, se queda atrás cuando Anya se mueve y deja paso a las piernas. Usa la misma imagen, en cualquier vista; no hay que dibujar nada distinto.

Se ajusta en `CLOTHS` de `build_painted.py`:

- `kHem`: más bajo = tela más suelta. `kTop`: lo mismo cerca de la cintura.
- `drag`: cuánto se va hacia atrás al correr. `inertia`: cuánto nota los arranques y frenazos.
- `damping`: más alto = deja de balancearse antes. `breeze`: brisa cuando está quieta.
- `legs`: cuánto la empujan las piernas. `maxOffset`: tope de lo que puede separarse del dibujo.

Si se quita una pieza de `cloths`, vuelve a balancearse rígida como antes.

## Retratos

`Assets/Resources/Portraits/Anya/<emocion>.png`. Hay: `neutral`, `happy`, `sad`, `surprised`, `angry`, `determined`, `annoyed`, `joyful_tears`. Faltan `worried` y `embarrassed`; mientras tanto se muestra `neutral`.

## Regenerar

`python tools/anya/build_painted.py` rehace el esqueleto y los clips de ciudad y combate, y conserva las poses de ataque editadas en Move Lab. No ejecutar `build_anya.py`: es el del boceto anterior y sobrescribiría estos datos.

## Espadas por rango

Anya lleva en la mano y en la funda el arma equipada (`CharacterStats.weaponIndex`, tabla `Gear.Weapons`). La Recruit Sword es la espada base y está en `Parts/`; las demás están en `Assets/Resources/Anya/Swords/<id>/`, y `anya_swords.json` dice por dónde se agarran y dónde está la punta. Solo la espada en uso se queda en memoria. Un arma sin dibujo (por ahora, Commander's Edge) se ve como la del rango anterior.

`python tools/anya/build_swords.py <carpeta de láminas> [id]` recorta la hoja, el puño y la funda de una lámina y arma las cinco imágenes. Para agregar una: guardar la lámina como `<id>.jpg` (hoja, puño y funda de izquierda a derecha, con el puño abajo), añadir su línea en `SWORDS` y ejecutarlo con ese id. Las láminas están en los archivos del proyecto, en `arte/anya/espadas/laminas`.

Una hoja curva (el sable) lleva además `curve`, los puntos del centro de la hoja: en las estocadas la línea del golpe sigue esa curva en vez de ir recta desde la punta.

El alcance de cada golpe sale de su `MoveData` más el `reach` del arma en `Gear.Weapons`, que crece con el rango. El script escribe cuánto mide cada espada de la mano a la punta: la diferencia con la Recruit Sword (0.71) debe coincidir con `reach`. Si se cambia `length`, hay que cambiar los dos.

## Magias

Las magias se lanzan con la mano izquierda; solo los tres slashes (`BlazingSlash`, `FrozenSlash` y `ThunderSlash`) usan la espada, con los keyframes del ataque sencillo. La espada y su proyectil golpean una sola vez a cada enemigo. `ThunderSlash` tendrá su propia animación (ataque de los más fuertes, de los últimos en conseguirse): levanta la espada al cielo con las dos manos, le cae un rayo, y hace un slash frontal que golpea el piso y lanza el rayo, que pega varias veces. Los gestos están en `MAGIC` y `MAGIC_MOVES` de `build_painted.py` (se regeneran con el script, no se guardan desde Move Lab): `empuje`, `alzar`, `barrer` y `suelo`, cada uno con una pose de carga y otra de soltar.

- `leftHand` en un keyframe cambia el dibujo de la mano izquierda (`"conjuro"` = `mano_puno_lejos__conjuro.png`, la mano abierta).
- `castBone` en el movimiento (`"handF"`) es la mano de donde sale el efecto: ahí se junta la energía y de ahí nace el proyectil. Los pilares y las novas conservan su zona de golpe.
