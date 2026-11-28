using System;
using System.Linq;
using System.IO;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using WantedExtensions.Core;

int passed = 0;
void Check(bool ok, string label) { if (!ok) throw new Exception(label); passed++; Console.WriteLine("PASS " + label); }
var config = new RerollSettings();
var counts = Enumerable.Range(0, 100).Select(r => Rules.RollCount(3, 5, config, r)).ToArray();
Check(counts.Count(n => n == 3) == 70 && counts.Count(n => n == 2) == 15 && counts.Count(n => n == 4) == 15,
    "all 100 outcomes implement the exact 70/15/15 distribution");
Check(Enumerable.Range(0,100).Count(r => Rules.RollCount(1,5,config,r)==1)==85, "minimum folds subtraction into unchanged");
Check(Enumerable.Range(0,100).Count(r => Rules.RollCount(5,5,config,r)==5)==85, "maximum folds addition into unchanged");
Check(Enumerable.Range(0,100).All(r => Rules.RollCount(1,1,config,r)==1), "single-slot board stays valid");
config.Plus=16;
try { config.Validate(); throw new Exception("invalid chances accepted"); } catch (ArgumentException) { Check(true,"invalid probability total rejected"); }
config.Plus=15;
config.CooldownSeconds=double.NaN;
try { config.Validate(); throw new Exception("NaN accepted"); } catch (ArgumentException) { Check(true,"invalid cooldown rejected"); }
config.CooldownSeconds=2;
Check(Rules.Fits(5,8,new[]{(4,7)}) && !Rules.Fits(5,2,new[]{(4,7)}), "occupied cells prevent unsafe shrinking");
Transaction Tx() => new() { Before="old", After="new", BeforeCount=3, AfterCount=3, Expires=15, CooldownUntil=2 };
var t=Tx();
Check(t.Busy(0) && t.Busy(3),"reservation stays locked beyond minimum cooldown while payment is pending");
Check(t.Decide(1,"old",true,false)=="committed", "valid paid reservation commits");
Check(t.Busy(1) && !t.Busy(2),"successful reroll retains two-second debounce");
Check(t.Decide(3,"new",true,false)=="committed", "duplicate receipt is idempotent");
t=Tx(); Check(t.Decide(15,"old",true,false)=="cancelled", "late payment cannot mutate board");
Check(t.Decide(16,"old",true,false)=="cancelled", "cancelled reservation cannot revive");
t=Tx(); Check(t.Decide(1,"changed",true,false)=="cancelled", "notice taken before commit aborts replacement");
t=Tx(); Check(t.Decide(1,"old",true,true)=="cancelled", "chest in use prevents commit");
t=Tx(); Check(t.Decide(1,"old",false,false)=="cancelled", "missing payment aborts replacement");
bool settingsAvailable = false, secondBoardResized = false, paymentRetried = false;
int settingsErrors = 0, resizeErrors = 0, paymentErrors = 0;
Maintenance.Run(
    () => settingsAvailable = true,
    new Action[] { () => throw new MissingMethodException("Inventory.Changed"), () => secondBoardResized = true },
    () => paymentRetried = true,
    _ => { settingsAvailable = false; settingsErrors++; }, _ => resizeErrors++, _ => paymentErrors++);
Check(settingsAvailable && settingsErrors == 0 && resizeErrors == 1,
    "missing chest API does not erase valid server settings");
Check(secondBoardResized, "one failing chest does not stop other boards resizing");
Check(paymentRetried, "chest API failure does not stop payment receipt retries");
Maintenance.Run(() => { }, Array.Empty<Action>(), () => throw new IOException("journal unavailable"),
    _ => settingsAvailable = false, _ => resizeErrors++, _ => paymentErrors++);
Check(settingsAvailable && paymentErrors == 1, "payment retry error does not masquerade as missing server settings");
paymentRetried = false;
Maintenance.Run(() => throw new ArgumentException("invalid server settings"), Array.Empty<Action>(),
    () => paymentRetried = true, _ => { settingsAvailable = false; settingsErrors++; }, _ => resizeErrors++, _ => paymentErrors++);
Check(!settingsAvailable && settingsErrors == 1, "actual settings failure still invalidates settings");
Check(paymentRetried, "pending payments can be reconciled even when new settings are invalid");
var oldHud = new NotificationFixtures.OldHud();
Check(Notification.TryShow(oldHud,"ShowMessage",NotificationFixtures.Kind.Center,"Please wait",out _) && oldHud.Text == "Please wait" && oldHud.Amount == 0 && oldHud.Icon == null,
    "legacy four-argument notification uses runtime defaults");
var newHud = new NotificationFixtures.NewHud();
Check(Notification.TryShow(newHud,"ShowMessage",NotificationFixtures.Kind.Center,"Reroll complete",out _) && newHud.Text == "Reroll complete" && newHud.PlaySound,
    "notification supports an added optional parameter and its default");
var character = new NotificationFixtures.Player();
Check(Notification.TryShow(character,"Message",NotificationFixtures.Kind.Center,"Need coins",out _) && character.Text == "Need coins",
    "fallback resolves inherited Character.Message with its current signature");
var unrelated = new NotificationFixtures.UnrelatedHud();
Check(!Notification.TryShow(unrelated,"ShowMessage",NotificationFixtures.Kind.Center,"Test",out _) && !unrelated.Called,
    "notification does not guess unsupported required arguments");
Check(!Notification.TryShow(newHud,"MissingMethod",NotificationFixtures.Kind.Center,"Test",out var missingError) && missingError is MissingMethodException,
    "absent notification method returns failure without throwing");
Check(!Notification.TryShow(new NotificationFixtures.BrokenHud(),"ShowMessage",NotificationFixtures.Kind.Center,"Test",out var hudError) && hudError is MissingMethodException,
    "notification dependency failure is contained instead of interrupting caller");
Check(!Notification.TryShow(null,"ShowMessage",NotificationFixtures.Kind.Center,"Test",out _),
    "headless server or uninitialised HUD is tolerated");
CompatibilityFixtures.Run(Check);
string repositoryRoot=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
ConfigFixtures.Run(Check,File.ReadAllText(Path.Combine(repositoryRoot,"thunderstore/friends.valheim.wantedextensions.cfg.example")));
ServerConnectionFixtures.Run(Check);
RerollFixtures.Run(Check);
DailyQuotaFixtures.Run(Check);
RewardStackFixtures.Run(Check);
if (args.Length > 0)
{
    using var stream = File.OpenRead(args[0]);
    using var pe = new PEReader(stream);
    var metadata = pe.GetMetadataReader();
    bool callsChanged = metadata.MemberReferences.Any(handle =>
    {
        var member = metadata.GetMemberReference(handle);
        if (metadata.GetString(member.Name) != "Changed" || member.Parent.Kind != HandleKind.TypeReference) return false;
        var type = metadata.GetTypeReference((TypeReferenceHandle)member.Parent);
        return metadata.GetString(type.Name) == "Inventory";
    });
    Check(!callsChanged, "plugin has no direct reference to the incompatible Inventory.Changed API");
    bool callsCharacterMessage = metadata.MemberReferences.Any(handle =>
    {
        var member = metadata.GetMemberReference(handle);
        if (metadata.GetString(member.Name) != "Message" || member.Parent.Kind != HandleKind.TypeReference) return false;
        var type = metadata.GetTypeReference((TypeReferenceHandle)member.Parent);
        return metadata.GetString(type.Name) is "Character" or "Player" or "Humanoid";
    });
    Check(!callsCharacterMessage, "plugin does not bind to a fixed Character/Player.Message signature");
    bool fixedInventoryApi = metadata.MemberReferences.Any(handle =>
    {
        var member = metadata.GetMemberReference(handle);
        if (member.Parent.Kind != HandleKind.TypeReference) return false;
        var type = metadata.GetTypeReference((TypeReferenceHandle)member.Parent);
        return metadata.GetString(type.Name) == "Inventory" && metadata.GetString(member.Name) is "RemoveItem" or "AddItem" or "CanAddItem";
    });
    Check(!fixedInventoryApi,"plugin does not bind to fixed inventory payment/refund signatures");
    bool privatePeerLookup = metadata.MemberReferences.Any(handle =>
    {
        var member = metadata.GetMemberReference(handle);
        if (metadata.GetString(member.Name) != "GetServerPeerID" || member.Parent.Kind != HandleKind.TypeReference) return false;
        return metadata.GetString(metadata.GetTypeReference((TypeReferenceHandle)member.Parent).Name) == "ZRoutedRpc";
    });
    Check(!privatePeerLookup,"plugin has no compiled call to inaccessible ZRoutedRpc.GetServerPeerID");
    Check(!metadata.AssemblyReferences.Any(handle => metadata.GetString(metadata.GetAssemblyReference(handle).Name)
        .StartsWith("SeneaL", StringComparison.OrdinalIgnoreCase)), "optional preview compatibility has no SeneaL assembly dependency");
    var pluginType = metadata.TypeDefinitions.Select(metadata.GetTypeDefinition).Single(type =>
        metadata.GetString(type.Namespace) == "WantedExtensions" && metadata.GetString(type.Name) == "Plugin");
    bool optionalSeneaL = pluginType.GetCustomAttributes().Any(handle =>
    {
        var attribute = metadata.GetCustomAttribute(handle);
        if (attribute.Constructor.Kind != HandleKind.MemberReference) return false;
        var constructor = metadata.GetMemberReference((MemberReferenceHandle)attribute.Constructor);
        if (constructor.Parent.Kind != HandleKind.TypeReference) return false;
        var type = metadata.GetTypeReference((TypeReferenceHandle)constructor.Parent);
        if (metadata.GetString(type.Namespace) != "BepInEx" || metadata.GetString(type.Name) != "BepInDependency") return false;
        var value = metadata.GetBlobReader(attribute.Value);
        return value.ReadUInt16() == 1 && value.ReadSerializedString() == "seneaL.valheim.ui" && value.ReadInt32() == 2;
    });
    Check(optionalSeneaL, "SeneaL load ordering uses a soft dependency, so servers and profiles without it can load");
    if (args.Length > 1)
        Check(metadata.GetAssemblyDefinition().Version == Version.Parse(args[1]), "packaged assembly has the expected release version");
}
Console.WriteLine($"{passed} checks passed.");
