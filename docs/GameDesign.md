# Squire of the Realm Guard — Game Design

**Engine:** Unity 6 (6000.1.13f1), 2D, Built-in render pipeline. **Art target:** painterly (Vanillaware look), bone-rigged; the player will draw the final art. **Current art:** free CC0 placeholders (Knight frame sprites, parallax backgrounds) and drawn placeholder portraits.

## Fantasy
A young squire of the realm guard uncovers a plot to resurrect an ancient evil using the souls of maidens. Side-scrolling beat 'em up with RPG growth.

## Title, Loading and Debug Start
- The game opens on `Title.unity` (New Game, Debug Start, Quit). New Game starts in the city at level 1. The pause menu goes back to it.
- **Debug Start** picks the stage, level, weapon, armor, sword combo, element and spells, enemies and items. The level unlocks combo slots, weapons, armor and any move or spell by its `requiredLevel`. Choices are remembered.
- **Stages** are listed in `Scripts/Start/Stages.cs`. All four run in `Arena.unity`; forest uses its painted background, and city, cave and crypt are placeholders drawn in code. When a stage gets its own Unity scene, change its `scene` there and add it to the build settings.
- Both `Title` and `Arena` must be in the build, Title first.

## World & Traversal
- All 2D. Cities, woods, caves, castles are **scenes made of streets/lanes**.
- Walk left/right along a street; **Up/Down at an intersection or door** moves to another street or enters/exits a building. No overworld map.

## Controls (2 action buttons)
| Input | Action |
|---|---|
| Attack (A) tap repeatedly | Combo chain (slots 1..N) |
| Up/Down/Forward + A | Strong attack (3 directional slots) |
| Special (B) | Preset magic/skill |
| Up/Down/Forward + B | 3 directional magic/skill slots |
| 1-4 (d-pad) | Quick item slots, used live in combat |
| F | Talk to a nearby character |
| Esc / Tab / Start | Pause menu |

Jump and dodge/evade were **removed from scope** for now. Keyboard: arrows/WASD move, J attack, K special.

## Combat Moves: Affinity System
- 8 base sword moves (e.g. Slash Up, Slash Down, Slash Horizontal, Pierce, Spin, Uppercut, Overhead, Sweep).
- Each move has **entry/exit stances**. Affinity(A→B) in 0..1 maps to **extra transition frames** (e.g. 0 extra frames for good, up to +10 recovery frames for bad). Slash Up → Slash Down → Pierce is smooth; Slash Up → Pierce → Slash Down is slow.
- Moves can be assigned to combo slots **and** to directional strong-attack slots.
- **Combo length** starts at 2, unlocks by level up to 6.
- UI shows the combo's total frame cost and per-link affinity (green/yellow/red).
- **Implemented rule:** a link with no penalty if the next move is on the previous move's good-follow-up list; +2 startup frames if the stances match; +8 otherwise. The penalty is added to the chained move's startup.
- **Queued attacks:** pressing attack mid-move queues **one** attack that starts when the current move fully ends. The queue is only accepted while the move can be followed by another combo hit, and it is cleared when the combo ends. Magic can still cancel recovery.
- **Moves unlock by level** (Slash Up/Down and Pierce L1, Horizontal L2, Rising Slash L3, Spin L4, Overhead L5, Low Sweep L6) and are assigned in the pause menu to any combo slot or strong-attack slot.
- **Fluidity pass (faster, Zelda-like combat) is deferred** until the combo design is settled.

## Rules: D&D Style Stats and Dice
- Three stats, all start at 10: **Strength, Dexterity, Intelligence**. **4 points per level**, assigned in the pause menu (confirm/reset). Modifier = floor((score − 10) / 2).
- **Attack roll:** d20 + STR modifier vs the enemy's AC (a natural 20 always hits, a natural 1 always misses). Spells use INT. Imbued sword skills use STR.
- **Combo rule:** if the first attack of a combo hits a target, the rest of that combo auto-hits it. If it misses, each following attack rolls again.
- **Damage:** weapon dice (d6 each) + STR modifier. One die at the start, **up to 8d6**. Magic damage = magic dice + INT modifier.
- **Armor class:** 10 + DEX modifier + armor bonus. Enemies roll d20 + attack bonus vs the player's AC.
- **Guild armory:** better weapons and armor are issued by rank (equip from the Status tab): weapons from 1d6 (L1) to 8d6 (L25), armor from +2 AC (L1) to +8 (L14).
- INT also raises max MP; max HP = 20 + 6 per level.

## Magic & Skills
- Choose a starting element: **Fire, Water/Ice, Lightning** (in the test scene E cycles them).
- MP resource, Skill Points to learn moves/spells.
- **Special sword skills** can be **imbued with magic** (a slash that also fires a projectile).
- Implemented: 4 specials per element, mapped to K, Up+K, Down+K, Forward+K.

| | K | Up+K | Down+K | Forward+K |
|---|---|---|---|---|
| Fire | Fire Bolt | Flame Pillar | Fire Wave (pierces) | Blazing Slash (imbued) |
| Ice | Ice Shard | Ice Spike | Frost Nova | Frozen Slash (imbued) |
| Lightning | Lightning Bolt (pierces) | Thunder Strike | Static Nova | Thunder Slash (imbued) |

Specials now inflict their element's status on enemies (see Items, Money and Status Effects). Burn kills still award XP and gold.

## Enemies
| Enemy | Role | Notes |
|---|---|---|
| Grunt | melee | 25 HP, AC 11, can poison the player |
| Brute | heavy melee | 60 HP, AC 13, immune to stun, can stun the player |
| Slinger | ranged | 18 HP, keeps ~5.5 m away and throws rocks (d20 vs AC like any attack) |
| Imp | fast melee | 14 HP, AC 13, immune to burn, takes x0.5 from fire and x1.5 from ice, can burn the player |
| Guard | armoured | 45 HP, AC 15, slow and hard-hitting, immune to chill, takes x1.5 from lightning and x0.75 from fire |
Elemental multipliers and status immunities are fields on `EnemyAI`; the enemy level tool in the test scene scales HP, AC, attack, damage, XP and gold. Enemy art is still the recoloured Knight frames, to be replaced.

## RPG Progression
XP → Level (HP/MP, 4 stat points, combo slots: 2 at the start, +1 every 3 levels up to 6). Guild gear by rank. Money from enemies and missions; treasure found in the world is sold to merchants.

## Items, Money and Status Effects
- **Money** drops from enemies and missions. **Treasure** (Old Coin, Silver Cup, Ruby) drops randomly and is sold at shops.
- **Consumables:** Small/Normal Health Potion, Mana Potion, Antidote (poison), Burn Salve (burn), Smelling Salts (stun), Panacea (heal 20 + cure all).
- **Quick slots (decided: hybrid):** four slots used **live in combat** with a short cooldown, plus a pause menu that stops the game to manage the pack, use items and assign slots.
- **Status effects (player and enemies):** Poison (2 dmg/s), Burn (damage per second set by the spell or the attacker), Stun (cannot act or move) and Slow (movement and attack timers at 60 % speed). Affected characters are tinted and shed particles of the status colour. Potions cure them on the player.
- **Magic statuses on enemies:** Fire burns for 10-12 s (2-3 dmg/s, 100 % chance). Ice chills (slows) for 6-8 s (60-100 %). Lightning stuns (immobilises) for 1.5-2.5 s (35-70 %).
- **Shop:** buy consumables, sell items (treasure at full value, consumables at half).

## Dialogue System (visual-novel style)
- Portraits of up to 3 characters (left / center / right), a text box at the bottom with typewriter text, and optional choice boxes. The speaking character is highlighted.
- **Portraits change with mood** (neutral, happy, sad, surprised, angry, worried, embarrassed). Art goes in `Resources/Portraits/<Name>/<mood>.png`; until then a drawn placeholder face shows the mood.
- **Scripts are plain text files** in `Assets/Resources/Dialogue/` (format documented in `README.txt` there): speakers with `[mood]` and `@position`, narration, choices with `-> label`, labels, jumps, `@if flag`, and events (`@give gold`, `@give item`, `@flag`, `@xp`, `@heal`, `@shop`, `@exit`, `@mood`, and custom events for quests/cutscenes).
- NPCs start a script with **F** when the player stands near. The game is paused during a conversation.

## Menus
- **Pause menu** (Esc / Tab / Start): **Status** (assign level-up points, guild armory), **Combo** (assign moves to the 6 combo slots and the 3 strong-attack slots with affinity preview), **Items** (use items, set quick slots). Shop opens from dialogue.
- **HUD:** HP/MP/XP bars, stats, AC, gold, combo chain with affinity links, current element specials, quick slots with cooldown, status effects, enemy health bars, floating damage numbers.

## First Slice (scope)
1. Squire with combo, queued attacks and hit effects (placeholder CC0 art: Knight sprites).
2. Combo system with 8 moves, affinity data, level-gated slots, configurable in a menu.
3. Magic: 3 elements with 4 specials each.
4. Enemies (grunts, brute) with status attacks, money and treasure drops, respawn tool and enemy-level scaling for testing.
5. Streets with parallax backgrounds; building doors and lane switching are **not built yet**.
6. XP/levels, stat assignment, guild gear, inventory/shop/quick slots, dialogue with NPCs.

## Status (what exists vs. what is pending)
- Built, **not yet compiled or playtested** by the agent (Unity cannot be run from here): everything above except the pending items.
- Pending: street/door traversal, missions/quests, save/load, skill points to learn new moves and spells, music and sound, final art (squire, enemies, portraits, UI), the combat fluidity pass.

## Character Rig and Animation (Anya)
- **Rig:** painted side-view parts in `Assets/Resources/Anya/Parts`, cut from the player's own sheets. Data is generated by `tools/anya/build_painted.py`; part names, views (front, 3/4 front, 3/4 back, back) and the city / combat modes are described in `tools/anya/ART_NAMING.md`.
- **15 bones:** spine, neck, near/far arm (arm, forearm, hand), hips, near/far leg (thigh, shin, foot). "Near" is the sword side; the near hand bone is the sword grip, so the blade can turn inside the fist. Hair, skirts and sheath swing as pendulums (`springK`, `springC`, `springMax` in the rig JSON).
- **Poses use absolute angles** (0 forward, 90 up, 180 back, 270 down), so they are easy to read and edit. All data is in `Assets/Resources/Anya/anya_rig.json` and `anya_anim.json`, generated by `tools/anya/build_painted.py` (edit the script and re-run, **or** edit the JSON by hand, not both).
- **Animations:** idle, walk (4-key cycle), hurt, stunned, death (fall back and lie down), and **one windup + one strike pose per sword move and per special**, with four stance poses (High / Mid / Low / Forward) as the entry and exit of every move.
- **How affinity shows:** each move blends previous pose → windup (startup frames) → strike (active frames) → its exit stance (recovery). A move with poor affinity has a longer startup and a longer way to travel between poses. Sword slashes leave a trail (coloured for magic).
- **Move Lab (`Squire > Build Move Lab`):** a scene to play any move or special slowly or frame by frame, with the real startup / active / recovery frames from the move assets, simulate chaining from another move to see the affinity penalty, and edit every pose with one slider per bone. "Save changes" writes `Assets/Resources/Anya/anya_anim.json`.
- **Face, shield and per-rank armor are not built.** The face is a blank oval for the player to draw.
- **Armor that changes with rank (feasible, deferred):** because every armor piece is a separate sprite on a fixed bone with a fixed pivot, a rank can swap the sprites for chest, skirt, belt, knee pads, boots and sleeves (and re-tint them) without touching any animation, as long as each set is drawn on the same part canvas and pivots. Cost is art, not code: about 10 pieces per armor set. Cheapest start: colour variants of the current shapes.

## Asset List
| Asset | Role | Destination |
|---|---|---|
| Squire parts (head, torso, arms, legs, sword) | Player puppet | Assets/Art/Squire |
| Grunt/Brute parts | Enemies | Assets/Art/Enemies |
| Town + woods parallax layers | Backgrounds | Assets/Art/Backgrounds |
| UI frames/icons | Menus | Assets/Art/UI |
| SFX/music | Feedback | Assets/Audio |

## Asset Production Plan (Test Assets)
Puedo ayudarte a crear estos assets con las herramientas de generación de imagen y audio de OhMyGame. El objetivo es un primer lote de **assets de prueba con calidad de placeholder**, suficiente para ejercitar el primer slice y que se podrá reemplazar por el arte final.

### Con qué assets puedo ayudarte
| Categoría | Qué puedo generar | Notas |
|---|---|---|
| **Personajes (piezas de puppet)** | Cabeza, torso, brazos, manos, piernas, pies y espada del Escudero; piezas de Grunt y Brute | Una pieza por imagen, fondo transparente, estilo painterly |
| **Fondos** | Capas parallax de calle del pueblo y del bosque (lejos, medio, cerca, suelo) | Se puede ampliar a cuevas y castillos |
| **UI** | Marcos, botones, barras de HP/MP/XP, iconos de elementos (Fuego, Agua/Hielo, Rayo), iconos de los 8 movimientos, iconos de objetos | Destino: Assets/Art/UI |
| **Retratos de diálogo** | Retratos por personaje y estado de ánimo (neutral, feliz, triste, sorprendido, enfadado, preocupado, avergonzado) | Ruta: `Resources/Portraits/<Nombre>/<mood>.png` |
| **Efectos y proyectiles** | Bolas de fuego, pilar de llamas, esquirlas de hielo, rayos, destellos de impacto | Se pueden generar como imágenes sueltas o por frames |
| **Audio (SFX)** | Golpe de espada, impacto, lanzamiento de magia (x3 elementos), clic de UI | Destino: Assets/Audio |
| **Música** | Loop de pueblo y loop de bosque | Destino: Assets/Audio |
| **Vídeo / 3D** | Posibles, pero fuera del alcance actual del juego 2D | Solo si los necesitas (por ejemplo, un tráiler o una cinemática) |

### Principios de producción
- **Piezas separadas:** cada parte del puppet como imagen independiente con fondo transparente y estilo painterly consistente, para riggear con Unity 2D Animation.
- **Estilo consistente:** reutilizar una misma descripción de estilo (painterly, tipo Vanillaware, contornos marcados, paleta cálida) en todos los prompts.
- **Pose neutra:** personajes de lado, en T-pose o pose relajada, con las extremidades separadas para facilitar el rig.
- **Nomenclatura:** `categoria_nombre_parte.png` (p. ej. `squire_arm_upper_r.png`), entregados en las carpetas de destino de la Asset List.
- **Iterar en pequeño:** generar un asset primero, revisarlo y luego hacer el resto del lote.

### Orden de los lotes
| Prioridad | Lote | Contenido | Destino |
|---|---|---|---|
| 1 | Piezas del Escudero | Cabeza, torso, brazos superiores/inferiores, manos, piernas superiores/inferiores, pies, espada | Assets/Art/Squire |
| 2 | Enemigos | Piezas de Grunt y de Brute | Assets/Art/Enemies |
| 3 | Fondos | Capas parallax de calle del pueblo y del bosque (lejos, medio, cerca, suelo) | Assets/Art/Backgrounds |
| 4 | UI | Marcos, botones, barras HP/MP, iconos de elementos (Fuego, Agua/Hielo, Rayo), iconos de movimientos (8) | Assets/Art/UI |
| 5 | Audio | Golpe de espada, impacto, magia (x3 elementos), clic de UI, loop de pueblo y loop de bosque | Assets/Audio |

### Límites conocidos
- Las piezas generadas pueden necesitar limpieza manual (recorte, pivotes, huesos) en Unity o en un editor de imágenes.
- No se garantiza la consistencia entre piezas generadas por separado, así que primero se generará una imagen de referencia del personaje completo para usarla como base de las piezas.
- Los ajustes de importación de Unity (Pixels Per Unit, modo de sprite, pivotes) habrá que configurarlos tras importar.
- Salto y esquiva están fuera del alcance actual, por lo que no hacen falta sus SFX.

### Preguntas antes de empezar
1. ¿Empiezo por el Escudero (prioridad 1) o prefieres otro lote primero?
2. ¿Alguna preferencia para el aspecto del Escudero (color de armadura, pelo, tipo de espada)?
3. ¿Tamaño/resolución objetivo del sprite (p. ej. personaje de ~512 px de alto)?

## Verification Note
Unity can't be playtested through OhMyGame tools; checks are limited to code compile review and any Unity batch-mode tests available.