using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml;

namespace BetterFallenAngel
{
    internal static class FallenAngelRewards
    {
        internal const string QuestDefName = "BFA_FallenAngel_Accept";
        internal const string ShuttleSentSignal = "pickupShipThing.SentSatisfied";

        internal static readonly (string DefName, int Count)[] Items =
        {
            ("Silver", 400),
            ("MedicineIndustrial", 10),
            ("Milira_SunPlateSteel", 30)
        };

        internal static void RepairMissingDefs(XmlNode part)
        {
            XmlNode quest = part?.ParentNode?.ParentNode;
            string questId = quest?["id"]?.InnerText;
            if (quest?["root"]?.InnerText != QuestDefName || string.IsNullOrEmpty(questId)
                || part["inSignal"]?.InnerText != $"Quest{questId}.{ShuttleSentSignal}"
                || !(part["thingDefs"] is XmlElement rewards)) return;

            var entries = rewards.ChildNodes.OfType<XmlElement>().ToArray();
            if (!entries.Select(entry => entry["count"]?.InnerText).SequenceEqual(Items.Select(item => item.Count.ToString())))
                return;

            for (int i = 0; i < entries.Length; i++)
            {
                XmlElement entry = entries[i];
                XmlElement def = entry["thingDef"];
                if (def != null && !string.IsNullOrWhiteSpace(def.InnerText) && def.InnerText != "null") continue;

                if (def == null)
                {
                    def = entry.OwnerDocument.CreateElement("thingDef");
                    entry.PrependChild(def);
                }
                def.RemoveAll();
                def.InnerText = Items[i].DefName;
            }
        }
    }
}
