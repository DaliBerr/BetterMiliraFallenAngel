using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Xml.Linq;

string repo = args.Length > 0 ? Path.GetFullPath(args[0]) : Directory.GetCurrentDirectory();
string game = args.Length > 1 ? args[1] : @"C:\Program Files (x86)\Steam\steamapps\common\RimWorld";
string managed16 = args.Length > 2 ? args[2] : Path.Combine(repo, "1.6/ExternalMods");
string miliraPath = args.Length > 3 ? args[3] : Path.Combine(repo, "../Rimworld_Assmb/Milira/3256974620/1.6/Assemblies/Milira.dll");
int checks = 0;
void Check(bool condition, string message)
{
    if (!condition) throw new Exception(message);
    checks++;
}

using AssemblyInfo milira = new(miliraPath);
foreach (var required in new[] {
    ("Milira.QuestNode_Root_FallenAngel", "AddSpawnPawnQuestParts"),
    ("Milira.QuestNode_Root_FallenMiliraJoin_WalkIn", "GeneratePawn"),
    ("Milira.IncidentWorker_GiveQuestExceptMiliraScenario", "CanFireNowSub"),
    ("Milira.MiliraGameComponent_OverallControl", "CheckMiliraPermanentEnemyStatus"),
    ("Milira.GoodwillSituationWorker_SlightThaw", "Active") })
    Check(milira.HasMethod(required.Item1, required.Item2), $"Milira patch target missing: {required}");

foreach (string version in new[] { "1.6", "1.7" })
{
    string managed = version == "1.6" ? managed16 : game;
    using AssemblyInfo core = new(Path.Combine(managed, "Assembly-CSharp.dll"));
    using AssemblyInfo mod = new(Path.Combine(repo, version, "Assemblies/BetterMiliraFallenAngel.dll"));
    Check(core.Version.Major == 1 && core.Version.Minor == (version == "1.6" ? 6 : 7), "Wrong game reference version");
    foreach (var required in new[] {
        ("Verse.Game", "LoadGame"), ("Verse.Pawn", "Kill"),
        ("RimWorld.Quest", "End"), ("RimWorld.QuestGen.QuestNode_Root_WandererJoin", "TestRunInt"),
        ("RimWorld.QuestGen.QuestNode_Root_WandererJoin", "AddSpawnPawnQuestParts"),
        ("RimWorld.QuestPart_DropPods", "ExposeData"), ("Verse.HediffComp", "CompPostTickInterval"),
        ("RimWorld.GoodwillSituationWorker_PermanentEnemy", "ArePermanentEnemies"),
        ("RimWorld.Faction", "BaseGoodwillWith"), ("RimWorld.Faction", "TryAffectGoodwillWith"),
        ("RimWorld.Pawn_GuestTracker", "get_HostFaction"), ("RimWorld.Pawn_GuestTracker", "get_IsPrisoner"),
        ("RimWorld.Pawn_GuestTracker", "get_IsSlave"), ("RimWorld.Pawn_GuestTracker", "SetGuestStatus"),
        ("RimWorld.Planet.WorldComponent", "FinalizeInit") })
        Check(core.HasMethod(required.Item1, required.Item2), $"{version} game API missing: {required}");
    Check(core.HasMethod("RimWorld.QuestGen.QuestNode_Root_WandererJoin", "GeneratePawn_NewTemp")
        || core.HasMethod("RimWorld.QuestGen.QuestNode_Root_WandererJoin", "GeneratePawn"), "No supported return-quest target");
    Check(core.HasField("RimWorld.GoodwillSituationManager", "cachedData"), "Goodwill cap cache field missing");
    Check(core.HasField("RimWorld.AbilityDef", "displayGizmoWhileUndrafted")
        && core.HasField("RimWorld.AbilityDef", "disableGizmoWhileUndrafted"),
        $"{version} undrafted ability fields missing");
    Check(mod.HasMethod("BetterFallenAngel.WorldComponent_BFA", "FinalizeInit"), "Early diplomacy restoration missing");
    Check(mod.HasMethod("BetterFallenAngel.MiliraDiplomacy", "Restore"), "Diplomacy repair missing");
    Check(mod.HasMethod("BetterFallenAngel.PawnMembership", "EnsurePlayerMembership"), "Bed repair missing");
    var references = mod.References();
    Check(references.ContainsKey(version == "1.6" ? "UnityEngine.CoreModule" : "UnityStubs"), "Wrong engine reference");
    Check(references["0Harmony"].Major == (version == "1.6" ? 2 : 3), "Wrong Harmony major version");

    XElement loadFolders = XDocument.Load(Path.Combine(repo, "LoadFolders.xml")).Root.Element("v" + version);
    var dlls = loadFolders.Elements("li").SelectMany(folder => {
        string directory = Path.Combine(repo, folder.Value == "/" ? "" : folder.Value, "Assemblies");
        return Directory.Exists(directory) ? Directory.EnumerateFiles(directory, "*.dll", SearchOption.AllDirectories) : Array.Empty<string>();
    }).ToArray();
    Check(dlls.Length == 1 && Path.GetFullPath(dlls[0]) == Path.GetFullPath(Path.Combine(repo, version, "Assemblies/BetterMiliraFallenAngel.dll")),
        $"{version} loads duplicate or foreign DLLs");
    Check(loadFolders.Elements("li").Any(folder => folder.Value == "Common"), "Shared definitions are not loaded");
    Console.WriteLine($"PASS: {version}; reference {core.Version}; Harmony {references["0Harmony"]}; one matching mod DLL.");
}

const string communicatorAbility = "BMA_Ability_Communicator";
XElement ability = XDocument.Load(Path.Combine(repo, "Common/Defs/Ability.xml")).Root.Elements("AbilityDef")
    .Single(def => (string)def.Element("defName") == communicatorAbility);
Check((bool?)ability.Element("displayGizmoWhileUndrafted") == true
    && (bool?)ability.Element("disableGizmoWhileUndrafted") == false,
    "The communicator must be visible and usable without drafting");
XElement communicator = XDocument.Load(Path.Combine(repo, "Common/Defs/ThingDef.xml")).Root.Elements("ThingDef")
    .Single(def => (string)def.Element("defName") == "BMA_Communicator");
Check(communicator.Element("comps").Elements("li").Any(comp =>
    (string)comp.Attribute("Class") == "BetterFallenAngel.CompProperties_GiveAbilityOnEquip"
    && (string)comp.Element("abilityDef") == communicatorAbility),
    "The communicator must still grant its ability on equip");

XElement rescueQuest = XDocument.Load(Path.Combine(repo, "Common/Defs/QuestScripeDef.xml")).Root.Element("QuestScriptDef");
string questDefName = (string)rescueQuest.Element("defName");
string languages = Path.Combine(repo, "Common/Languages");
XElement translatedQuest = XDocument.Load(Path.Combine(languages,
    "ChineseSimplified/DefInjected/QuestScriptDef/BFA_FallenAngel_Accept.xml")).Root;
XElement chineseLegacy = XDocument.Load(Path.Combine(languages, "ChineseSimplified/Keyed/zh-cn.xml")).Root;
XElement englishLegacy = XDocument.Load(Path.Combine(languages, "English/Keyed/en-us_from_zh-cn.xml")).Root;
foreach (var (signal, translationKey, legacyKey) in new[] {
    ("QuestShuttle", "ShuttleArrived", "BFA_FA_Accept_ShuttleArrived"),
    ("pickupShipThing.Destroyed", "ShuttleDestroyed", "BFA_FA_Accept_Destroyed") })
{
    XElement signalNode = rescueQuest.Descendants("li").Single(node => (string)node.Element("inSignal") == signal);
    XElement letter = signalNode.Descendants("li").Single(node => (string)node.Attribute("Class") == "QuestNode_Letter");
    foreach (var (field, suffix) in new[] { ("label", "Label"), ("text", "Text") })
    {
        XElement entry = letter.Element(field);
        string english = (string)englishLegacy.Element($"{legacyKey}_{suffix}");
        string chinese = (string)chineseLegacy.Element($"{legacyKey}_{suffix}");
        Check(!string.IsNullOrWhiteSpace(english) && (string)entry == english
            && (string)entry.Attribute("TKey") == translationKey + suffix, $"Invalid English shuttle letter {signal}/{field}");
        Check(!string.IsNullOrWhiteSpace(chinese)
            && (string)translatedQuest.Element($"{questDefName}.{translationKey}{suffix}.slateRef") == chinese.Trim(),
            $"Missing or inconsistent Chinese shuttle letter {signal}/{field}");
    }
}

foreach (string xml in Directory.EnumerateFiles(Path.Combine(repo, "Common"), "*.xml", SearchOption.AllDirectories))
{
    XElement root = XDocument.Load(xml).Root;
    if (root.Name == "LanguageData" && Path.GetFileName(Path.GetDirectoryName(xml)) == "Keyed")
    {
        Check(root.Element("Close") == null && root.Element("Back") == null, "Terminal translations override global UI keys");
        Check(root.Element("BFA_CloseTerminal") != null && root.Element("BFA_CommunicatorBack") != null,
            "Missing terminal button translation");
    }
    checks++;
}
Console.WriteLine($"PASS: {checks} API, artifact, XML and load-folder checks.");

sealed class AssemblyInfo : IDisposable
{
    private readonly FileStream stream;
    private readonly PEReader pe;
    private readonly MetadataReader metadata;
    private readonly Dictionary<string, TypeDefinition> types;
    public Version Version => metadata.GetAssemblyDefinition().Version;
    public AssemblyInfo(string path)
    {
        stream = File.OpenRead(path);
        pe = new PEReader(stream);
        metadata = pe.GetMetadataReader();
        types = metadata.TypeDefinitions.Select(metadata.GetTypeDefinition)
            .Where(type => !type.IsNested).ToDictionary(type => metadata.GetString(type.Namespace) + "." + metadata.GetString(type.Name));
    }
    public bool HasMethod(string type, string method) => types.TryGetValue(type, out var definition)
        && definition.GetMethods().Select(metadata.GetMethodDefinition).Any(member => metadata.GetString(member.Name) == method);
    public bool HasField(string type, string field) => types.TryGetValue(type, out var definition)
        && definition.GetFields().Select(metadata.GetFieldDefinition).Any(member => metadata.GetString(member.Name) == field);
    public Dictionary<string, Version> References() => metadata.AssemblyReferences.Select(metadata.GetAssemblyReference)
        .ToDictionary(reference => metadata.GetString(reference.Name), reference => reference.Version);
    public void Dispose() { pe.Dispose(); stream.Dispose(); }
}
