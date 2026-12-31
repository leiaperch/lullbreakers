<p align="center"><img src="docs/images/banner.jpg" alt="Lullbreaker: seven musicians by a fire in the badlands. Music is banned. Play anyway." width="100%"></p>

<h1 align="center">Lullbreaker</h1>

<p align="center">A roguelike deckbuilder where every turn is a bar of music.<br>
Made with Unity 6 for Android.<br>
<a href="https://play.google.com/store/apps/details?id=com.altaxia.lullbreakers">Google Play</a> (free) · <a href="https://lullbreaker.com">Website</a> · <a href="https://www.altaxia.fr/projets/lullbreakers/">Project page</a> · <a href="README.fr.md">Lire en français</a></p>

The city has one song left. It is a lullaby, it never stops, and it has put everyone to sleep. Eleven banned musicians cross three districts to wake it up.

A turn lasts four beats. You hold five cards, each one costs beats, and spending all four plays a full bar. Every card adds a layer to the song of the fight. Win, and the whole track plays.

<p align="center">
<img src="docs/images/fight.jpg" alt="A fight, with a hand of five cards and four beats to spend" width="31%">
<img src="docs/images/champions.jpg" alt="Choice of a champion" width="31%">
<img src="docs/images/story.jpg" alt="A page of a champion's comic" width="31%">
</p>

## Eleven champions, eleven sounds

| Champion | Genre | How they fight |
|---|---|---|
| Rasp | Grunge | Quiet cards build Feedback, then it all comes out at once |
| Keena | Gothic | Burns her own cards to grow a choir |
| Lathe | Industrial | Cards loop and replay like an engine |
| Bodge | Punk | A small deck, broken and rebuilt during the run |
| Rally | Hardcore | Plays off the crowd and the pit |
| Mend | Metalcore | Chains cards in order, then drops a breakdown |
| Fray | Emo | Turns lost Voice into Heartache, and screams it back |
| Tarry | Trip-hop | Cards wait in the night sky and fall a turn later |
| Crank | Nu metal | Samples the enemy's next move and plays it back |
| Pager | Electronicore | Plugs effects into a rack |
| Silt | Doom | Buries enemies in sludge until they stop moving |

Each one has a deck, a comic-book story, a personal boss and two challenges.

![Six card illustrations, in ink with a touch of colour](docs/images/cards.png)

## How it is built

The rules live in [`Assets/Scripts/Engine`](Assets/Scripts/Engine), about 14,000 lines of plain C# that know nothing about Unity. The screen only shows what the engine says happened.

```mermaid
flowchart LR
    W["Web prototype<br>JavaScript"] -- "recorded games" --> T["Golden traces"]
    T -- "replayed line by line" --> E["C# engine<br>cards, map, enemies"]
    E --> S["Simulator<br>bots, balancing"]
    E --> U["Unity<br>fight, comic, sound"]
    U --> A["Android app"]
```

- **A port that can be checked.** The game started as a web prototype. Both versions share the same random generator, so the C# tests replay fights and full runs recorded in JavaScript. One different card fails the test.
- **Balancing with bots.** A simulator plays thousands of runs to compare champions and enemies. The results are in [`docs`](docs/simulation-ennemis.md) (in French).
- **Music in layers.** Each champion has loops that start and stop with the cards played, on the same beat.
- **More than 1,400 tests** cover the rules, the champions, the map, the shop and the screens.

![A wrecked van and a loudspeaker in the badlands](docs/images/badlands.jpg)

| Folder | Content |
|---|---|
| `Assets/Scripts/Engine` | Rules, champions, map and simulator |
| `Assets/Scripts/Game` | Screens, sound and saves |
| `Assets/Scripts/ServicesAndroid` | Ads, purchases, consent and statistics |
| `Assets/Tests` | Tests and golden traces |
| `tools/golden` | Scripts that record the traces |

## Open the project

1. Install Unity 6000.0.85f2 with Android support.
2. Open the folder, then play `Assets/Scenes/Main.unity`.

The settings of the published app (Firebase, AdMob, signing) are not in this repository. An Android build needs your own.

## Credits and rights

Game design, story and code: Léïa Percherancier. Voices and music: made with ElevenLabs. Fonts: Anton, Special Elite and Permanent Marker.

This repository shows how a published game is made. It has no open source licence: you are welcome to read the code; please ask before reusing anything, art, characters and music included.
