# Graduation Choice

A Barotrauma mod that lets the Assistant **choose** which specialization tree they graduate into, instead of getting a random one from Graduation Ceremony.

Built for Barotrauma **1.15.40.0**.

## What it does

- The last row of the Assistant's **Apprentice** tree (Graduation Ceremony) becomes a popup, like Apprenticeship.
- The popup has one option per specialization tree of each apprenticeship job:

  | Job | Options |
  |---|---|
  | Captain | Gunslinger, Skipper, Politician |
  | Medical Doctor | Xenologist, Medic, Chemist |
  | Security Officer | Frogman, Enforcer, Gunner |
  | Mechanic | Scrapper, Machinist, Brawler |
  | Engineer | Weapons Engineer, Electrician, Physicist |

- Only the options of the job you chose with Apprenticeship can be picked, and only those are shown. The popup narrows as soon as you select an apprenticeship, even before you apply it.
- Picking an option gives every talent of that tree, the same way the base game's Graduation Ceremony does, plus the Ceremonial Sword recipe.
- As in the base game, you can graduate once per character. A Mindwipe removes the granted tree and lets you graduate again.

## Requirements

- [Lua For Barotrauma](https://steamcommunity.com/sharedfiles/filedetails/?id=2559634234) (LuaCs), with C# enabled ("Enable C# for this session" when the game asks).

### Without the C#

If C# is off, or a server runs without it, the mod still works but falls back to the base game's behaviour: every option is shown and picking one gives a **random** tree of your apprenticeship job.

## Multiplayer

The server decides which tree is given, so the server needs the mod with C# enabled. Players without the C# see every job's options in the popup, but the server only accepts the options of their apprenticeship job.

## Existing saves

Characters who already took the base game's Graduation Ceremony keep it: it stays counted in the tree (no refunded point, the Apprentice tree stays finished), they see it in the popup, and nobody else can pick it. After a Mindwipe they can graduate with this mod.

## Compatibility

- The mod replaces the whole Assistant talent tree (`Talents/TalentTrees.xml`). It conflicts with other mods that change the Assistant tree, and needs updating if a game update changes that tree.
- Works with **Unlock Both Talents**.

## Files

| Path | Contents |
|---|---|
| `filelist.xml` | Content package definition |
| `Talents/TalentTrees.xml` | Assistant tree override with the graduation popup |
| `Talents/Talents.xml` | The 15 graduation options (with the base game's random tree as a fallback) |
| `Texts/English.xml` | Names and descriptions |
| `CSharp/Shared/GraduationChoice.cs` | Gives the chosen tree, restricts options to the apprenticeship job |
| `CSharp/Client/GraduationMenuFilter.cs` | Hides other jobs' options in the popup |
| `CSharp/RunConfig.xml` | LuaCs run settings |
