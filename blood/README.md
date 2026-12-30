# Anya Edge Master en Blood

Port del proyecto Unity (5.4.1) de este repositorio a [Blood](https://github.com/anomalyco/blood) 0.0.27,
compilado a WebAssembly.

## Jugar

Descarga `dist/AnyaEdgeMaster.html` y ábrelo con doble clic en cualquier navegador moderno.
No necesita servidor ni instalación.

| Tecla | Efecto |
|---|---|
| `C` | Alterna entre modo **fiel** (por defecto) y modo **con controles** (reinicia la escena) |
| `→` | En modo con controles, camina mientras esté pulsada |

El modo con controles también se activa abriendo la página con `?controles=1`.

## Los dos modos

**Fiel.** Es lo que hace el proyecto Unity tal como está en el repositorio: el fondo y Anya en
reposo. `AnyaMove.cs` no está asignado a ningún objeto y nunca llama a `anim.SetBool`, así que
las flechas no cambian nada.

**Con controles.** Entrega los campos del script al Animator. Conectado literalmente no funciona,
así que este modo cambia dos condiciones de transición (ver `src/game.blood`):

| Transición | En Unity | En este modo |
|---|---|---|
| Idle → Start Walk | `isGround && isIdle` | `isGround && !isIdle` |
| Walk → Stop Walk | `isWalkingFwd && isIdle` | `!isWalkingFwd && isIdle` |

Anya camina en el sitio: el script calcula `horizontalMovement` pero nunca mueve el Transform.

## Qué está portado

- Escena: cámara ortográfica, color de fondo y `uglyBG`.
- Prefab `Anya`: jerarquía de huesos y 18 piezas visibles, con sus pivotes.
- Las 4 animaciones, con la interpolación Hermite de Unity.
- El controlador `Anya.controller`: estados, exit times y mezclas de 0,25 s.
- El script `AnyaMove.cs`.

No se portan las herramientas de editor de Spriter2UnityDX: solo importan el `.scml` dentro de Unity.

## Código

| Archivo | Contenido |
|---|---|
| `src/data.blood` | Datos generados desde los archivos de Unity |
| `src/pose.blood` | Curvas, mezcla y jerarquía |
| `src/game.blood` | Animator, script y cámara |
| `src/web.blood` | Exportaciones WebAssembly |
| `web/index.html` | Capa de navegador: carga imágenes, teclado y canvas |
| `tools/convert.py` | Regenera `src/data.blood` desde los binarios de Unity (`pip install UnityPy`) |

## Compilar

Requiere Blood 0.0.27, Clang 16+, `wasm-ld` y Python 3.

```sh
blood test
./build.sh
```

`build.sh` se ha probado solo en Linux. En Windows, desde esta carpeta (sin probar):

```powershell
blood build anya.main --target wasm32-unknown-unknown --emit cdylib -o dist/anya.wasm
python -I tools/bundle.py dist/anya.wasm dist/AnyaEdgeMaster.html
```

El HTML generado se guarda en el repositorio para poder jugar sin compilar: vuelve a ejecutar
`build.sh` tras cambiar el código.
