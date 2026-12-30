# Anya Edge Master en Blood

Port del juego de Unity (`../Assets`) al lenguaje [Blood](https://github.com/anomalyco/blood) 0.0.27,
compilado a WebAssembly. Todo el juego (reglas, combate, enemigos, rig de huesos, dibujo, menús,
tienda y diálogos) está en Blood; `web/index.html` solo carga las imágenes, lee la entrada y pinta.

## Jugar

Abre `dist/AnyaEdgeMaster.html` en un navegador. Es un único archivo, sin servidor.

| Tecla | Acción |
|---|---|
| Flechas / WASD | Moverse |
| J | Atacar (con Arriba/Abajo/Adelante: golpe fuerte) |
| K | Magia (con dirección: otros hechizos) |
| E | Cambiar elemento |
| 1-4 | Usar objeto rápido |
| F | Hablar |
| Espacio / Enter | Avanzar el diálogo |
| Esc / Tab | Menú |
| R, H, F1, F4, F3 | Pruebas: reaparecer, curar, +50 XP, subir nivel, reiniciar |

También funciona con mando. Variantes: `?jugadora=princesa` y `?fondo=seaview`.

## Compilar y probar

```sh
blood test                 # pruebas de reglas, combate, diálogos y dibujo
./build.sh                 # genera dist/AnyaEdgeMaster.html (necesita Pillow)
python3 -I tools/convert.py   # tras cambiar datos o arte en Assets/
```

## Código

| Archivo | Contenido | Original en Unity |
|---|---|---|
| `rules`, `status`, `actors` | movimientos, objetos, estados, personajes | `Rules/`, `Combat/`, `Items/` |
| `combat`, `sim`, `fx` | combate, física a 60 Hz, partículas | `PlayerCombat`, `Enemy`, `Projectile`, `Fx` |
| `rig`, `flip`, `scene` | animación y escenario | `AnyaRig`, `FlipbookRig`, `CameraFollow` |
| `hud`, `menu`, `dialogue`, `ui` | interfaz | `DebugHud`, `GameMenu`, `Dialogue*` |
| `app`, `web`, `draw` | fotograma, exportaciones, lista de dibujo | bootstrap |
| `data_*` | generados por `tools/convert.py` | |

## Diferencias con Unity

- MoveLab (herramienta de editor) y los scripts `PuppetRig`/`PuppetBuilder`, sin uso, no se portaron.
- Los retratos de diálogo y los habitantes siguen siendo figuras provisionales, como en el original.
- El port sigue el código C#, que no se pudo ejecutar para compararlos lado a lado.
