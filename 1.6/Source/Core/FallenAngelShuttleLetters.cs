using System.Linq;
using RimWorld;
using Verse;

namespace BetterFallenAngel
{
    internal static class FallenAngelShuttleLetters
    {
        internal static void RestoreSavedLetters()
        {
            // Quest templates and delivered letters are both saved with resolved text.
            if (Find.QuestManager != null)
            {
                foreach (Quest quest in Find.QuestManager.QuestsListForReading)
                {
                    if (quest.root?.defName != FallenAngelRewards.QuestDefName) continue;

                    foreach (QuestPart_Letter part in quest.PartsListForReading.OfType<QuestPart_Letter>())
                        RestoreLetter(part.letter as ChoiceLetter);
                }
            }

            if (Find.LetterStack != null)
            {
                foreach (ChoiceLetter letter in Find.LetterStack.LettersListForReading.OfType<ChoiceLetter>())
                    RestoreLetter(letter);
            }
        }

        private static void RestoreLetter(ChoiceLetter letter)
        {
            if (letter == null) return;

            string label = letter.Label.RawText;
            string text = letter.Text.RawText;
            if (label == "BFA_FA_Accept_ShuttleArrived_Label" || label == "BFA_FA_Accept_Destroyed_Label")
                letter.Label = label.Translate();
            if (text == "BFA_FA_Accept_ShuttleArrived_Text" || text == "BFA_FA_Accept_Destroyed_Text")
                letter.Text = text.Translate();
        }
    }
}
