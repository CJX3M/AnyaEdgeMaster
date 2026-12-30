# DIALOGUE SCRIPT FORMAT
# One file per conversation: Assets/Resources/Dialogue/<name>.txt
# Start it from code with DialogueRunner.Instance.Play("<name>"), or give an Npc component the file name.
# Lines starting with # are comments. Blank lines are ignored.
#
# --- Speaking -------------------------------------------------------------
#   Name: text
#   Name [mood]: text                 mood changes the portrait (neutral, happy, sad, surprised, angry, worried, embarrassed)
#   Name [mood] @left: text           @left / @center / @right picks the screen position (kept until changed)
#   * Narration text.                 no portrait, no name tag
#   Use \n inside a line for a line break.
#
# --- Portraits ------------------------------------------------------------
#   Art goes in Assets/Resources/Portraits/<Name>/<mood>.png (import as Sprite).
#   A missing mood falls back to neutral.png; with no art at all a drawn placeholder face is shown.
#
# --- Choices --------------------------------------------------------------
#   ? Optional prompt text
#   - First option -> label
#   - Second option -> other_label
#   (an option without "-> label" simply continues with the next line)
#
# --- Flow -----------------------------------------------------------------
#   :label                            jump target
#   -> label                          jump
#   @if flag_name -> label            jump when the flag is set      (@ifnot for the opposite)
#   @end                              close the conversation
#
# --- Events ---------------------------------------------------------------
#   @give gold 100        @take gold 20
#   @give item health_potion 2        @take item antidote 1
#   @flag name            @unflag name              story flags, usable by @if and by game code (GameState.HasFlag)
#   @xp 50                @heal
#   @shop id id id...     opens the shop with those item ids when the conversation ends
#   @exit Name            removes a portrait from the stage
#   @mood Name sad        changes a portrait without a line of text
#   Anything else is passed to DialogueRunner.CustomEvent(command, args) so the game can react (quests, cutscenes...).
#
# Item ids live in Assets/Scripts/Systems/Items.cs (ItemDatabase).
