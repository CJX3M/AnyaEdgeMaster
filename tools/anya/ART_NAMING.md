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
- El orden de dibujado por vista va en `viewOrders`: `{"part":"sword","view":"back34","order":10}`.

## Piezas

`cabeza` (sin pelo), `cabello_frente`, `cabello_atras`, `tiara`, `torso`, `cinturon`, `falda`, `sobrefalda_cerca`, `sobrefalda_lejos`, `espada`, `vaina_con_espada`, `vaina_vacia`, y con `_cerca` y `_lejos`: `brazo` (hombro a codo), `antebrazo`, `mano_abierta`, `mano_puno`, `muslo`, `rodillera`, `bota` (rodilla a tobillo), `pie`.

## Qué vistas hay ya

- Perfil: completa.
- 3/4 de frente (`__front34`): completa, salvo puños, espada, vaina y el brazo derecho (`brazo_cerca`), que usan la imagen de perfil. La hombrera va pintada dentro de `brazo_lejos__front34`.
- 3/4 de espaldas, frente y espalda: todavía no están en el juego.

Para verlas en Unity: `Squire > Build Move Lab` y los botones `View`.

## Modos ciudad y combate

La velocidad en ciudad es `cityMoveSpeed` en `PlayerController` (1.5; en combate se usa `moveSpeed`). El paso se acelera o frena solo para que los pies no patinen, gracias a `stride` del clip `Walk`.

Cada pieza de `anya_rig.json` puede llevar `"mode": "city"` o `"combat"` (vacío = siempre visible). `AnyaRig` entra en combate cuando hay un enemigo vivo a menos de `combatRange`, al atacar o al recibir un golpe, y vuelve al modo ciudad `combatLinger` segundos después. Clips: `Idle` y `Walk` en ciudad, `CombatIdle` y `CombatWalk` en combate.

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

## Retratos

`Assets/Resources/Portraits/Anya/<emocion>.png`. Hay: `neutral`, `happy`, `sad`, `surprised`, `angry`, `determined`, `annoyed`, `joyful_tears`. Faltan `worried` y `embarrassed`; mientras tanto se muestra `neutral`.

## Regenerar

`python tools/anya/build_painted.py` rehace el esqueleto y los clips de ciudad y combate, y conserva las poses de ataque editadas en Move Lab. No ejecutar `build_anya.py`: es el del boceto anterior y sobrescribiría estos datos.
