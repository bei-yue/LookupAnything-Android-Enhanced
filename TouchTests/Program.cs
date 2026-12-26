using System.Linq;
using Pathoschild.Stardew.LookupAnything.Framework.Fields;
using System.Reflection.Metadata;
using System;
using System.Threading;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input.Touch;
using Pathoschild.Stardew.LookupAnything.Framework;
using Pathoschild.Stardew.LookupAnything.Framework.Lookups;
using StardewValley;
using StardewValley.Menus;
using StardewModdingAPI;

var c = new ModConfig();
TouchSlot? shown = null;
var gate = new MenuTouch(() => c, s => shown = s);
gate.Install("tests.lookup.touch", new IMonitor());
void Check(bool ok, string name)
{
    if (!ok) throw new Exception(name);
    Console.WriteLine("PASS " + name);
}
void Tap(IClickableMenu menu, int y = 10, int x = 10)
{
    menu.receiveLeftClick(x,y);
    menu.releaseLeftClick(x,y);
}
void Open(IClickableMenu? menu)
{
    Game1.activeClickableMenu = menu;
    gate.Changed(menu);
    shown = null;
}
void Double(IClickableMenu menu, int y, object expected, string name)
{
    Open(menu);
    int before = menu.presses, released = menu.releases;
    Tap(menu,y);
    Tap(menu,y,14);
    Check(shown?.Value == expected && menu.presses == before && menu.releases == released, name);
}
var game = new GameMenu();
Double(game,10,game.page.inventory.actualInventory[0],"bag");
var chest = new ItemGrabMenu();
Double(chest,10,chest.ItemsToGrabMenu.actualInventory[0],"upper");
Double(chest,90,chest.inventory.actualInventory[0],"lower");
chest.heldItem = chest.ItemsToGrabMenu.actualInventory[0];
Game1.player.CursorSlotItem = chest.heldItem;
Double(chest,10,chest.heldItem,"selected item still in chest");
Game1.player.CursorSlotItem = null;
chest.heldItem = null;
var mobile = new MobileChest();
mobile.chestInventory.inventory[0].name = "";
Double(mobile,10,mobile.chestInventory.actualInventory[0],"mobile chest subclass and unnamed slot");
Double(mobile,90,mobile.inventory.actualInventory[0],"mobile chest lower");
Open(chest);
for (int i=0;i<2;i++)
{
    chest.receiveLeftClick(10,10);
    gate.InputReleased();
    gate.Tick();
}
Check(shown?.Value == chest.ItemsToGrabMenu.actualInventory[0] && chest.presses == 0,"SMAPI release fallback");
chest.child = chest.ItemsToGrabMenu;
Double(chest,10,chest.ItemsToGrabMenu.actualInventory[0],"inventory child belongs to chest");
chest.child = null;
chest.ItemsToGrabMenu.offset = 1;
chest.ItemsToGrabMenu.actualInventory.Add(new Item());
Double(chest,10,chest.ItemsToGrabMenu.actualInventory[1],"native scroll position wins over slot label");
chest.ItemsToGrabMenu.offset = -1;
Open(chest);
gate.InputPressed(new(10,10));
chest.receiveLeftClick(10,10);
gate.InputMoved(new(30,40));
gate.InputReleased();
gate.Tick();
Thread.Sleep(310);
gate.Tick();
Check(chest.presses == 0 && chest.releases == 0,"missing native release after drag does not transfer");
var shop = new ShopMenu();
Double(shop,10,shop.forSale[1],"shop offset");
Double(shop,90,shop.inventory.actualInventory[0],"sell");
var craft = new CraftingPage();
var recipe = new CraftingRecipe();
craft.pagesOfCraftingRecipes.Add(new(){[new()] = recipe});
Double(craft,10,recipe,"recipe without inventory member");
Tap(craft,90);
Check(craft.presses == 1 && craft.releases == 1,"missing grid passes through");
var note = new JunimoNoteMenu {currentPageBundle = new(), ingredientList = [new()]};
note.currentPageBundle.ingredients.Add(("12",1,0));
Double(note,10,note.currentPageBundle,"bundle");
var collection = new CollectionsPage {collections = [[[new()]]]};
Double(collection,10,"0","collection");
var achievement = new CollectionsPage {currentTab = CollectionsPage.achievementsTab, collections = [[],[],[],[],[[new()]]]};
Double(achievement,10,achievement,"achievement via real page");
Check(shown?.QueryPoint?.Y == 10, "achievement uses UI point");
var social = new SocialPage();
Double(social,10,social.SocialEntries[0].Character,"social entry by character");
social.characterSlots[0].myID = 5;
Check(TouchSlot.Find(social,new(10,10),c) == null,"skip bad social index");
var bill = new Billboard();
Double(bill,10,bill,"calendar day");
var profile = new ProfileMenu();
Double(profile,10,profile.Current.Character,"profile");
var skills = new SkillsPage();
Double(skills,10,skills,"skills");
Game1.player.hat = new();
Double(game,110,Game1.player.hat,"worn hat via mobile members");
c.AndroidExtraPages = false;
Check(TouchSlot.Find(game,new(10,110),c) == null && TouchSlot.Find(bill,new(10,10),c) == null, "extra pages opt-out");
Check(TouchSlot.Find(game,new(10,10),c) != null,"extra pages opt-out keeps bag");
c.AndroidExtraPages = true;
Open(shop);
Tap(shop);
Thread.Sleep(310);
gate.Tick();
Check(shop.presses == 1 && shop.releases == 1 && !Game1.uiMode,"single");
Tap(shop);
shop.currentItemIndex = 0;
Thread.Sleep(310);
gate.Tick();
Check(shop.presses == 1,"cancel changed stock");
Tap(shop);
Open(chest);
gate.Tick();
Check(shop.presses == 1,"cancel menu switch");
chest.receiveLeftClick(10,10);
chest.leftClickHeld(40,10);
chest.releaseLeftClick(40,10);
Check(chest.presses == 1 && chest.releases == 1 && chest.holds == 1,"drag");
chest.receiveLeftClick(10,10);
Thread.Sleep(370);
chest.leftClickHeld(10,10);
chest.releaseLeftClick(10,10);
Check(chest.presses == 2 && chest.releases == 2 && chest.holds == 2,"hold");
Tap(chest);
Tap(chest,90);
Check(chest.presses == 3 && shown == null,"different slots");
gate.Changed(chest);
c.AndroidChest = false;
Tap(chest);
Check(chest.presses == 4,"disable top");
Double(chest,90,chest.inventory.actualInventory[0],"independent lower");
c.AndroidChest = true;
chest.shippingBin = true;
Tap(chest);
Check(chest.presses == 5,"shipping off");
Open(shop);
Tap(shop);
Tap(shop,10,50);
Check(shown == null && shop.presses == 2,"distance threshold");
gate.Changed(shop);
Tap(shop);
shop.forSale[0].Stack++;
Thread.Sleep(310);
gate.Tick();
Check(shop.presses == 2,"cancel stack change");
shop.heldItem = new();
Tap(shop);
Check(shop.presses == 3,"held item bypass");
shop.heldItem = null;
c.AndroidMenuDoubleTap = false;
Tap(shop);
Check(shop.presses == 4,"menu switch off");
c.AndroidMenuDoubleTap = true;
Double(shop,10,shop.forSale[0],"repeat pair");
Open(null);
int lookups = 0, resolves = 0;
var target = new ITarget(SubjectType.Crop, new object());
Vector2 resolvedPoint = default;
int saves = 0;
var world = new WorldTouch(() => c, (tile,point) => { resolves++; resolvedPoint = point; return target; },
    t => { lookups++; return true; }, s => shown = s, () => saves++);
ICursorPosition At(int x,int y) => new(new(x*2,y*2),new(x/32,y/32));
bool Click(int x=450, int y=150)
{
    bool suppress = world.Press(At(x,y));
    world.Release();
    return suppress;
}
bool Lens() => Click(world.Lens.X + 8,world.Lens.Y + 8);
Click(); Click(); Click(16,550); Click(950,540);
Check(resolves == 0 && lookups == 0 && !world.Armed,"default ignores map and joystick combo");
Check(Lens() && world.Armed,"lens arms on scaled UI");
Check(!Click(25,510) && !Click(880,530) && resolves == 0 && world.Armed,"control masks when armed");
Game1.player.Moving = true;
Check(!Click() && resolves == 0,"moving");
Game1.player.Moving = false;
Game1.player.UsingTool = true;
Check(!Click() && resolves == 0,"tool");
Game1.player.UsingTool = false;
world.Press(At(450,150)); world.Move(At(475,150)); world.Release();
Check(resolves == 0 && world.Armed,"drag rejected");
world.Press(At(450,150)); Thread.Sleep(370); world.Release();
Check(resolves == 0 && world.Armed,"long press rejected");
TouchPanel.Touches = [new(1,TouchLocationState.Pressed,new(900,300)),new(2,TouchLocationState.Pressed,new(100,50))];
Click();
Check(resolves == 0 && world.Armed,"two fingers");
TouchPanel.Touches.RemoveAt(1);
world.Press(At(450,150));
world.Release();
Check(resolves == 0,"ignore early synthetic release");
TouchPanel.Touches.Add(new(3,TouchLocationState.Pressed,new(50,150)));
world.Tick(); TouchPanel.Touches.Clear(); world.Tick();
Check(resolves == 0,"second finger arriving mid-tap");
Check(Click() && lookups == 1 && !world.Armed && resolvedPoint == new Vector2(900,300),"manual tap at original world coordinate and disarm");
Check(!Lens() && !world.Armed,"cooldown");
Thread.Sleep(530);
c.AndroidCooldown = 0;
c.AndroidOneShot = false;
Lens(); Click(); Click();
Check(lookups == 3 && world.Armed,"persistent manual");
Lens();
Check(!world.Armed,"cancel lens");
c.AndroidMode = "All";
Click(); Click(520,165);
Check(lookups == 3,"far taps");
world.Cancel();
Click();
target = new(SubjectType.Crop, new object());
Click();
Check(lookups == 3,"different target");
Click(); Check(lookups == 4,"same target pair");
Click(); Check(lookups == 4,"third tap does not reopen");
world.Cancel();
c.AndroidCrops = false;
Click(); Click();
Check(lookups == 4,"world category disabled");
c.AndroidCrops = true;
c.AndroidMode = "Menus";
Game1.onScreenMenus.Add(new Toolbar());
Game1.player.Items.Add(new());
Game1.player.Moving = true;
Click(80,10); Click(80,10);
Check(shown == null,"moving near toolbar");
Game1.player.Moving = false;
Click(80,10); Click(80,10);
Check(shown?.Value == Game1.player.Items[0],"toolbar with simulated UI scale");
shown = null;
Click(); Click();
Check(world.Lens == Rectangle.Empty && lookups == 4,"menus only");
c.AndroidMode = "World";
Click(80,10); Click(80,10);
Check(shown == null && !c.TouchMenus,"world only");
Click(); Click();
Check(lookups == 5,"world only pair");
c.AndroidMode = "Off";
Click(80,10); Click(80,10); Click(); Click();
Check(shown == null && lookups == 5 && world.Lens == Rectangle.Empty && !c.TouchMenus,"all off");
c.AndroidMode = "Manual";
c.AndroidLensSize = 100;
c.AndroidLensX = 100;
c.AndroidLensY = 100;
Check(world.Lens == new Rectangle(900,500,100,100),"lens placement and size");
Check(c.AndroidDragLens, "drag enabled by default");
world.Press(At(920,530));
world.Move(At(470,280));
Check(world.Lens == new Rectangle(450,250,100,100) && saves == 0 && c.AndroidLensX == 100,"preview retains grab offset without disk writes");
Thread.Sleep(370);
world.Release();
Check(!world.Armed && saves == 1 && c.AndroidLensX == 50 && c.AndroidLensY == 50,"long drag saves once without arming");
world.Press(At(480,270));
world.Move(At(484,272));
world.Release();
Check(world.Armed && saves == 1,"slight movement still taps");
world.Press(At(480,270));
world.Move(At(0,0));
world.Release();
Check(world.Armed && world.Lens == new Rectangle(0,0,100,100) && saves == 2,"drag clamps to top left and retains armed state");
c.AndroidDragLens = false;
world.Press(At(30,20));
world.Move(At(400,200));
world.Release();
Check(world.Armed && world.Lens.X == 0 && saves == 2,"locked drag does not tap or move");
Lens();
Check(!world.Armed && saves == 2,"locked lens still taps");
c.AndroidDragLens = true;
TouchPanel.Touches = [new(2,TouchLocationState.Pressed,new(40,40))];
world.Press(At(20,20));
world.Release();
TouchPanel.Touches[0] = new(2,TouchLocationState.Moved,new(940,540));
world.Tick();
Check(world.Lens == new Rectangle(450,250,100,100) && saves == 2,"scaled finger drag after suppressed SMAPI release");
world.Move(At(70,50));
Check(world.Lens.X == 450 && world.Lens.Y == 250,"cursor cannot override captured finger");
TouchPanel.Touches.Add(new(3,TouchLocationState.Pressed,new(0,50)));
world.Tick();
TouchPanel.Touches.Clear();
world.Release();
Check(!world.Armed && saves == 2 && world.Lens.X == 0,"second finger cancels preview");
TouchPanel.Touches = [new(4,TouchLocationState.Pressed,new(40,40))];
world.Press(At(20,20));
TouchPanel.Touches[0] = new(4,TouchLocationState.Released,new(1990,1190));
world.Tick();
TouchPanel.Touches.Clear();
world.Release();
Check(world.Lens == new Rectangle(900,500,100,100) && saves == 3 && !world.Armed,"touch release clamps bottom right and saves once");
world.Press(At(940,540));
world.Move(At(350,150));
world.Cancel();
world.Release();
Check(world.Lens.X == 900 && saves == 3,"cancelled drag restores old position");
Game1.uiViewport = new Rectangle(0,0,640,360);
Check(world.Lens == new Rectangle(540,260,100,100),"position scales with viewport");
c.AndroidShowLens = false;
Check(world.Lens == Rectangle.Empty,"lens hidden");
Constants.TargetPlatform = GamePlatform.Windows;
Check(!new ModConfig().ToggleLookupOnDoubleTap,"desktop defaults preserved");

// Inspect the actual release assembly without loading the desktop game.
if (args.Length != 0)
{
    using var file = System.IO.File.OpenRead(args[0]);
    using var pe = new System.Reflection.PortableExecutable.PEReader(file);
    var metadata = pe.GetMetadataReader();
    bool directGrid = false;
    foreach (var handle in metadata.MemberReferences)
    {
        var member = metadata.GetMemberReference(handle);
        if (member.Parent.Kind != HandleKind.TypeReference)
            continue;
        var owner = metadata.GetTypeReference((TypeReferenceHandle)member.Parent);
        if (metadata.GetString(owner.Name) == "CraftingPage" && metadata.GetString(member.Name) == "inventory")
            directGrid = true;
    }
    Check(!directGrid,"no desktop CraftingPage.inventory reference in Release DLL");
    Check(metadata.GetString(metadata.GetAssemblyDefinition().Name) == "LookupAnything","release assembly name");
}

Check(QueryMath.Runway(28, 0, s => s == 0, false) == 0, "day 28 can still harvest");
Check(QueryMath.Runway(26, 1, s => s is 1 or 2, false) == 30, "continuous summer and fall");
Check(QueryMath.Runway(27, 3, s => s is 3 or 0, false) == 29, "winter to spring wraps");
Check(QueryMath.Runway(28, 0, s => s is 0 or 2, false) == 0, "gap blocks later season");
Check(QueryMath.Runway(21, 2, _ => false, true) == null, "greenhouse has no deadline");
Check(QueryMath.Runway(18, 3, _ => true, false) == null, "all seasons");
Check(QueryMath.Runway(1, 0, s => s == 1, false) == -1, "out of season seed");
Check(QueryMath.HarvestCount(3, 2, -1, 1) == 1, "one day spare");
Check(QueryMath.HarvestCount(3, 2, -1, 2) == 0, "two-day delay misses harvest");
Check(QueryMath.HarvestCount(8, 2, 3, 0) == 3 && QueryMath.HarvestCount(8, 2, 3, 1) == 2, "one delay costs one regrowth");
Check(QueryMath.HarvestCount(0, 0, 5, 0) == 1, "ready on last day");
Check(QueryMath.Total(155, 12) == 1860, "stack at game unit price");
Check(QueryMath.Total(int.MaxValue, 4) == 8589934588L, "stack total uses 64-bit arithmetic");
Check(QueryMath.Share(10, 200) == 0.05m, "small output chance retains decimals");
Check(QueryMath.Percent(0.0000001m).StartsWith("<"), "tiny chance never shown as zero");
Check(QueryMath.Percent(99.999999m).StartsWith(">"), "near-certain chance not guaranteed");
Check(QueryMath.Percent(0m) == "0%", "explicit zero");
Check(!QueryMath.Covers([1],[1,1],(_,_) => true), "one fish cannot fill two slots");
Check(QueryMath.Covers([1,1],[1,1],(i,j) => i == 0 || j == 0), "reassign flexible slot to leave named ingredient available");
Check(QueryMath.Covers([2,4],[4,2],(i,j) => i == 0 || j == 0), "split stacks without reuse");
Check(!QueryMath.Covers([9,1],[2,2],(i,j) => i == j), "unmatched stacks cannot make up shortage");
Check(!QueryMath.Covers([], [1], (_,_) => false), "no materials");

if (args.Length > 1)
{
    System.Collections.Generic.HashSet<string> Refs(string path)
    {
        using var stream = System.IO.File.OpenRead(path);
        using var assembly = new System.Reflection.PortableExecutable.PEReader(stream);
        var md = assembly.GetMetadataReader();
        var result = new System.Collections.Generic.HashSet<string>();
        foreach (var handle in md.MemberReferences)
        {
            var member = md.GetMemberReference(handle);
            if (member.Parent.Kind != HandleKind.TypeReference)
                continue;
            var owner = md.GetTypeReference((TypeReferenceHandle)member.Parent);
            if (md.GetString(owner.Namespace).StartsWith("Stardew"))
                result.Add(md.GetString(owner.Name) + "." + md.GetString(member.Name));
        }
        return result;
    }
    var refs = Refs(args[0]);
    refs.ExceptWith(Refs(args[1]));
    Console.WriteLine("New game API references by name: " + string.Join(", ", refs));
}

var plant = new Crop();
Game1.player.professions.Add(Farmer.agriculturist);
var planted = new Pathoschild.Stardew.Common.DataParsers.CropDataParser(plant, true);
Check(planted.DaysToFirstHarvest == 6 && planted.GetNextHarvest().DaysSinceStart == 27, "planted phases exclude sentinel and no duplicate profession bonus");
var seed = new Pathoschild.Stardew.Common.DataParsers.CropDataParser(plant, false);
Check(seed.DaysToFirstHarvest == 5, "unplanted seed accounts for profession once");
plant.fullyGrown.Value = true;
plant.currentPhase.Value = 4;
plant.dayOfCurrentPhase.Value = 2;
Check(new Pathoschild.Stardew.Common.DataParsers.CropDataParser(plant, true).GetNextHarvest().DaysSinceStart == 27, "regrowth countdown");
plant.dayOfCurrentPhase.Value = 0;
Check(new Pathoschild.Stardew.Common.DataParsers.CropDataParser(plant, true).CanHarvestNow, "regrowth ready today");

int rowCount = 51;
var query = new QueryPage("test", q => q.List(Enumerable.Range(1, rowCount).Select(n => new GenericField("test", n.ToString()))));
var first = query.GetData().Cast<GenericField>().ToArray();
Check(first.Length == 26 && first[24].Text == "25" && first[^1].Text == "下一页","page size and Chinese labels");
((LinkField)first[^1]).Tap();
Check(query.Dirty,"pagination requests redraw");
var second = query.GetData().Cast<GenericField>().ToArray();
Check(!query.Dirty && second[1].Text == "26" && second[25].Text == "50","second page no duplicates");
((LinkField)second[^1]).Tap();
var last = query.GetData().Cast<GenericField>().ToArray();
Check(last.Length == 2 && last[1].Text == "51","partial last page");
((LinkField)last[0]).Tap();
Check(query.GetData().Cast<GenericField>().ElementAt(1).Text == "26","previous page");
query.Toggle("scope","bag",() => rowCount = 3).Tap();
Check(query.GetData().Cast<GenericField>().First().Text == "1","filter resets page offset");
query.Toggle("scope","none",() => rowCount = 0).Tap();
Check(query.GetData().Cast<GenericField>().Single().Text == "没有符合要求的结果","empty filter result");
Check(QueryMath.PriceLine(150, 3) == "150g × 3 = 450g" && QueryMath.PriceLine(100, 3) == "100g × 3 = 300g", "sample quality prices and stack display");
Check(!QueryMath.CanCheckBag(true, 1, 2, false), "unresolved recipe condition stays unknown");
Check(!QueryMath.CanCheckBag(false, 0, 1, false), "machine script never treated as craftable");
Check(!QueryMath.CanCheckBag(true, 0, 2, true), "unsupported ingredient stays unknown");
Check(QueryMath.CanCheckBag(true, 0, 2, false), "ordinary known ingredients can be counted");

// Exercise the actual Harmony patches against separate time-gate and clock doubles.
var pauseConfig = new ModConfig();
var searchPage = new Pathoschild.Stardew.LookupAnything.Components.SearchMenu();
var lookupPage = new Pathoschild.Stardew.LookupAnything.Components.LookupMenu();
var detailsPage = new Pathoschild.Stardew.LookupAnything.Components.LookupMenu();
var frame = new GameTime();
const string pauseId = "tests.lookup.pause";
void ClockCheck(IClickableMenu? menu, bool paused, string label)
{
    Game1.activeClickableMenu = menu;
    int before = Game1.ClockTicks;
    bool pass = Game1.shouldTimePass();
    Game1.UpdateGameClock(frame);
    Check(pass == !paused && Game1.ClockTicks == before + (paused ? 0 : 1), label);
}
Check(pauseConfig.PauseTimeDuringLookup, "pause enabled when setting absent");
Constants.TargetPlatform = GamePlatform.Windows;
LookupTimePause.Install(pauseId, () => pauseConfig, new IMonitor());
ClockCheck(lookupPage, false, "desktop time behavior unchanged");
Constants.TargetPlatform = GamePlatform.Android;
Context.IsWorldReady = true;
LookupTimePause.Install(pauseId, () => pauseConfig, new IMonitor());
ClockCheck(null, false, "unobstructed map clock runs");
ClockCheck(game, false, "ordinary menu under native rules");
ClockCheck(searchPage, true, "search pauses gate and clock");
ClockCheck(lookupPage, true, "search to lookup stays paused");
ClockCheck(detailsPage, true, "nested query stays paused");
ClockCheck(lookupPage, true, "return to lookup stays paused");
ClockCheck(searchPage, true, "return to search stays paused");
ClockCheck(null, false, "close final search restores map");
ClockCheck(lookupPage, true, "direct map lookup pauses");
Check(!Game1.shouldTimePass(true), "single-player time query with optional argument");
int ticksAtOpen = Game1.ClockTicks;
for (int i = 0; i < 1000; i++)
    Game1.UpdateGameClock(frame);
Check(Game1.ClockTicks == ticksAtOpen, "no accumulated clock ticks during long read");
ClockCheck(chest, false, "lookup replaced by normal chest uses native rules");
Game1.NativePause = true;
Game1.activeClickableMenu = detailsPage;
Check(!Game1.shouldTimePass(), "existing pause stays active in detail");
Game1.activeClickableMenu = chest;
Check(Game1.NativePause && !Game1.shouldTimePass(), "returning to paused chest never unpauses it");
Game1.NativePause = false;
ClockCheck(null, false, "closing chest resumes without catch-up");
pauseConfig = new ModConfig { PauseTimeDuringLookup = false };
ClockCheck(searchPage, false, "replaced GMCM config takes effect without restart");
ClockCheck(detailsPage, false, "disabled override for details");
Game1.NativePause = true;
Check(!Game1.shouldTimePass(), "disabled override respects native pause");
Game1.NativePause = false;
pauseConfig.PauseTimeDuringLookup = true;
ClockCheck(detailsPage, true, "reenabling pause applies immediately");
Context.IsMultiplayer = true;
ClockCheck(detailsPage, false, "multiplayer and split-screen gate unchanged");
ClockCheck(searchPage, false, "multiplayer search clock unchanged");
Context.IsMultiplayer = false;
Context.IsWorldReady = false;
ClockCheck(lookupPage, false, "no world or title screen never pauses");
Context.IsWorldReady = true;
ClockCheck(null, false, "no leftover pause after save change");

// android.7 — actual WorldTouch gate, with a stub for target hit testing.
Game1.uiViewport = new Rectangle(0,0,1000,600);
Game1.onScreenMenus.Clear();
Game1.displayHUD = true;
Game1.player.Moving = Game1.player.UsingTool = false;
Context.IsPlayerFree = true;
TouchPanel.Touches.Clear();
var v7 = new ModConfig { AndroidCooldown = 0 };
int waterOpened = 0;
var selectedTile = new ITarget(SubjectType.FishingWater,new Vector2(3,4));
var waterTouch = new WorldTouch(() => v7, (_,_) => selectedTile, _ => { waterOpened++; return true; },_=>{},()=>{});
void WaterTap(int x=400,int y=200) { waterTouch.Press(At(x,y)); waterTouch.Release(); }
WaterTap(); WaterTap();
Check(waterOpened == 0 && !v7.EnableTileLookups && v7.AndroidWater,"manual mode ignores unarmed water taps");
WaterTap(waterTouch.Lens.X + 8,waterTouch.Lens.Y + 8); WaterTap(10,590);
Check(waterOpened == 0 && waterTouch.Armed,"joystick mask applies to water");
WaterTap();
Check(waterOpened == 1 && !waterTouch.Armed,"manual water works with raw tiles disabled");
v7.AndroidMode = "All";
WaterTap();
selectedTile = new ITarget(SubjectType.FishingWater,new Vector2(4,4));
WaterTap();
Check(waterOpened == 1,"different water tiles cannot form a pair");
WaterTap();
Check(waterOpened == 2,"matching water double tap works");
v7.AndroidWater = false;
WaterTap(); WaterTap();
Check(waterOpened == 2,"water toggle disables water");
selectedTile = new ITarget(SubjectType.Tile,new Vector2(4,4));
v7.AndroidWater = true;
WaterTap(); WaterTap();
Check(waterOpened == 2,"water toggle does not enable ordinary tiles");
v7.EnableTileLookups = true;
WaterTap(); WaterTap();
Check(waterOpened == 3,"raw tile opt-in retained");

Check(DetailRules.InArea(null,"Lake",true,true) && DetailRules.InArea("Lake","Lake",true,true),"unrestricted or matching fish area");
Check(!DetailRules.InArea("River","Lake",true,true) && !DetailRules.InArea("River",null,true,true),"fish area mismatch or missing");
Check(!DetailRules.InArea(null,null,false,true) && !DetailRules.InArea(null,null,true,false),"bobber and player must both match");
Check(DetailRules.InTime(600,600,1900) && !DetailRules.InTime(1900,600,1900) && DetailRules.InTime(2510,2000,2600),"time window boundaries and after midnight");
Check(DetailRules.FishingStatus(false,false,false)==DetailGroup.Available,"ordinary known fish conditions");
Check(DetailRules.FishingStatus(false,false,true)==DetailGroup.Uncertain,"unknown script does not pass");
Check(DetailRules.FishingStatus(false,true,true)==DetailGroup.Unmet,"known failure takes precedence over unknown");
Check(DetailRules.FishingStatus(true,true,false)==DetailGroup.Seasonal,"other season classification");
Check(DetailRules.Rank(DetailGroup.Uncertain) < DetailRules.Rank(DetailGroup.Unmet) && DetailRules.Rank(DetailGroup.Available) < DetailRules.Rank(DetailGroup.Uncertain),"fish alternatives take best matching rule");
Check(v7.AndroidDetails && v7.AndroidStickyHeader && v7.AndroidRowHeight==48 && !v7.AndroidCloseOutside,"mobile defaults on old config");
Check(!DetailRules.Folded(DetailGroup.Available,v7) && DetailRules.Folded(DetailGroup.Seasonal,v7),"current fish visible and other seasons folded");
v7.AndroidGroupStates["Seasonal"] = false;
Check(!DetailRules.Folded(DetailGroup.Seasonal,v7),"saved group preference wins");
v7.AndroidRememberGroups = false;
Check(DetailRules.Folded(DetailGroup.Seasonal,v7),"ignore stored fold when memory off");
v7.AndroidCollapseGroups = false;
Check(!DetailRules.Folded(DetailGroup.Raw,v7),"disable folding shows all groups");
Check(DetailScroll.Stack(330,40,50,false) && DetailScroll.Stack(800,280,50,false) && DetailScroll.Stack(800,40,600,false),"narrow screen, long label and long value stack");
Check(!DetailScroll.Stack(700,100,150,false) && DetailScroll.Stack(700,100,150,true),"short text inline, custom renderer stacked");
Check(DetailScroll.ThumbHeight(300,600)==100 && DetailScroll.ThumbHeight(300,6000)==40 && DetailScroll.ThumbHeight(25,6000)==25,"scroll thumb sizing");
Check(DetailScroll.Offset(30,60,1000)==500 && DetailScroll.Offset(-1,60,1000)==0 && DetailScroll.Offset(75,60,1000)==1000 && DetailScroll.Offset(5,0,1000)==0,"scroll track midpoint, bounds and zero travel");
float fling = 1200;
float drift = DetailScroll.Fling(ref fling,0.016f);
Check(drift>0 && drift<20 && fling<1200,"inertia decays after release");
for(int n=0;n<100;n++) DetailScroll.Fling(ref fling,0.016f);
Check(fling==0,"inertia stops");
Check(DetailScroll.Tap(2,2,false,false,80,400) && !DetailScroll.Tap(2,3,false,false,80,400),"same touch target required");
Check(!DetailScroll.Tap(2,2,true,false,80,400) && !DetailScroll.Tap(2,2,false,true,80,400) && !DetailScroll.Tap(2,2,false,false,400,400),"drag, inertia cancellation and hold do not open links");
var pages = new System.Collections.Generic.Stack<IClickableMenu>();
pages.Push(chest); pages.Push(searchPage); pages.Push(lookupPage);
DetailStack.CloseLookups(pages);
Check(pages.Count==1 && pages.Peek()==chest && lookupPage.Disposed && searchPage.Disposed,"close chain disposes lookup and search but preserves chest instance");
pages.Clear();
DetailStack.CloseLookups(pages);
Check(pages.Count==0,"direct map close has no host");

var fakeFont = new Microsoft.Xna.Framework.Graphics.SpriteFont();
var wrapped = new Pathoschild.Stardew.LookupAnything.Components.DetailText(fakeFont,
    [new FormattedText("彩虹鳟鱼",entity:game),new FormattedText("鲤鱼",entity:chest)],30);
Check(wrapped.Height==48 && wrapped.Width==30 && wrapped.Runs.Count==3,"Chinese text wraps into measured lines");
Check(wrapped.Runs[1].Entity==game && wrapped.Runs[2].Entity==chest && wrapped.Runs[2].Bounds.X==10,"wrapped and adjacent links retain separate targets");
var areas = new System.Collections.Generic.List<(Rectangle Area,object Entity)>();
wrapped.Draw(new(),fakeFont,30,-25,new(30,0,30,20),areas);
Check(areas.Count==2 && areas[0].Area==new Rectangle(30,0,10,20) && areas[1].Area==new Rectangle(40,0,20,20),"only visible link fragments are hit targets");
var graphemes = new Pathoschild.Stardew.LookupAnything.Components.DetailText(fakeFont,"a\u0301鱼",10,Color.Black);
Check(graphemes.Runs.Count==2 && graphemes.Runs[0].Text=="a\u0301","narrow layout preserves combining marks");
Check(Pathoschild.Stardew.LookupAnything.Components.DetailText.Shorten(fakeFont,"很长的名字",30)=="很长…" && Pathoschild.Stardew.LookupAnything.Components.DetailText.Shorten(fakeFont,"",-1)=="","title truncation and tiny widths");
WaterTests.Run(Check);
Pathoschild.Stardew.LookupAnything.Framework.Lookups.Items.ItemSubject.TestProducts(Check);

AcquisitionTests.Run(Check);

ProcessingTests.Run(Check);
