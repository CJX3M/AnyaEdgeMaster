# Anya – nombres de archivo para cambio de perspectiva

Cada pieza tiene tres vistas. La actual es **front** (3/4 frontal) y no cambia de nombre. Las otras llevan el sufijo `__side` o `__back`, en la misma carpeta (`Assets/Resources/Anya/Parts/`).

Reglas:
- Mismo tamaño de lienzo (px) y mismo punto de unión que la imagen front. Si el tamaño difiere, Unity avisa en la consola.
- Una pieza sin imagen para una vista conserva la front.
- Importación automática: 100 px por unidad, pivote al centro (la posición real la da `anya_rig.json`).

| Pieza (front, ya existe) | Perfil | Espalda 3/4 |
|---|---|---|
| `_0039_Brazo-Izquierdo.png` | `_0039_Brazo-Izquierdo__side.png` | `_0039_Brazo-Izquierdo__back.png` |
| `_0038_Mano-Izquierda.png` | `_0038_Mano-Izquierda__side.png` | `_0038_Mano-Izquierda__back.png` |
| `_0011_Falta-abierta-trasero.png` | `_0011_Falta-abierta-trasero__side.png` | `_0011_Falta-abierta-trasero__back.png` |
| `_0040_AnteBrazo-Izquierdo.png` | `_0040_AnteBrazo-Izquierdo__side.png` | `_0040_AnteBrazo-Izquierdo__back.png` |
| `_0027_Abdomen.png` | `_0027_Abdomen__side.png` | `_0027_Abdomen__back.png` |
| `_0029_Cuerpo.png` | `_0029_Cuerpo__side.png` | `_0029_Cuerpo__back.png` |
| `_0004_Cabeza.png` | `_0004_Cabeza__side.png` | `_0004_Cabeza__back.png` |
| `_0003_Tiara.png` | `_0003_Tiara__side.png` | `_0003_Tiara__back.png` |
| `_0002_Cabello.png` | `_0002_Cabello__side.png` | `_0002_Cabello__back.png` |
| `_0033_Muslo-Izuiqerdo.png` | `_0033_Muslo-Izuiqerdo__side.png` | `_0033_Muslo-Izuiqerdo__back.png` |
| `_0012_Armadura.png` | `_0012_Armadura__side.png` | `_0012_Armadura__back.png` |
| `_0032_Bota-Izquierda.png` | `_0032_Bota-Izquierda__side.png` | `_0032_Bota-Izquierda__back.png` |
| `_0028_caderas.png` | `_0028_caderas__side.png` | `_0028_caderas__back.png` |
| `_0023_MusloDerecho.png` | `_0023_MusloDerecho__side.png` | `_0023_MusloDerecho__back.png` |
| `_0022_Bota-Derecha.png` | `_0022_Bota-Derecha__side.png` | `_0022_Bota-Derecha__back.png` |
| `_0007_AnteBrazo-Derecho.png` | `_0007_AnteBrazo-Derecho__side.png` | `_0007_AnteBrazo-Derecho__back.png` |
| `_0006_Brazo-Derecho.png` | `_0006_Brazo-Derecho__side.png` | `_0006_Brazo-Derecho__back.png` |
| `_0005_Mano-derecha.png` | `_0005_Mano-derecha__side.png` | `_0005_Mano-derecha__back.png` |
| `_0031_Pie-Izquierdo.png` | `_0031_Pie-Izquierdo__side.png` | `_0031_Pie-Izquierdo__back.png` |
| `_0020_Pie-Derecho.png` | `_0020_Pie-Derecho__side.png` | `_0020_Pie-Derecho__back.png` |
| `_0030_RodillraIzquierda.png` | `_0030_RodillraIzquierda__side.png` | `_0030_RodillraIzquierda__back.png` |
| `_0017_Falda-abierta-2-iqzuierda.png` | `_0017_Falda-abierta-2-iqzuierda__side.png` | `_0017_Falda-abierta-2-iqzuierda__back.png` |
| `_0015_cinturon.png` | `_0015_cinturon__side.png` | `_0015_cinturon__back.png` |
| `_0016_Falda-Abierta-2-derecha-.png` | `_0016_Falda-Abierta-2-derecha-__side.png` | `_0016_Falda-Abierta-2-derecha-__back.png` |
| `_0021_RodilleraDerecha.png` | `_0021_RodilleraDerecha__side.png` | `_0021_RodilleraDerecha__back.png` |

Prioridad sugerida para los giros grandes: `_0012_Armadura`, `_0029_Cuerpo`, `_0027_Abdomen`, `_0004_Cabeza`, `_0002_Cabello`, `_0003_Tiara`, `_0011_Falta-abierta-trasero`, faldas y cinturón.

## Pista de cambio (anya_anim.json, en `moves[].swaps` o `clips[].swaps`)

```json
"swaps": [
  {"phase": "Active",   "t": 0.4, "view": "side"},
  {"phase": "Recovery", "t": 0.0, "view": "back"},
  {"phase": "Recovery", "t": 0.7, "view": "front", "only": ["chestArmor"]}
]
```

- `phase`: Startup, Active o Recovery. `t`: progreso 0..1 dentro de esa fase. En clips, `t` son segundos y no lleva `phase`.
- `view`: front, side o back. `only` (opcional): nombres de pieza o de sprite; si falta, cambian todas.
- Al empezar un movimiento, y en reposo, todo vuelve a `front`.
- Orden de dibujado por vista (opcional, en `anya_rig.json`): `"viewOrders": [{"part":"sword","view":"back","order":10}]`.
- SlashDown ya trae un ejemplo (lado en el golpe, espalda en la recuperación, frente al 70 %).