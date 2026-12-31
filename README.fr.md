<p align="center"><img src="docs/images/banner.jpg" alt="Lullbreaker : sept musiciens autour d'un feu dans les badlands. La musique est interdite. Joue quand même." width="100%"></p>

<h1 align="center">Lullbreaker</h1>

<p align="center">Un roguelike de cartes où chaque tour est une mesure de musique.<br>
Fait avec Unity 6 pour Android.<br>
<a href="https://play.google.com/store/apps/details?id=com.altaxia.lullbreakers">Google Play</a> (gratuit, en anglais) · <a href="https://lullbreaker.com">Site</a> · <a href="https://www.altaxia.fr/projets/lullbreakers/">Page du projet</a> · <a href="README.md">Read in English</a></p>

Il ne reste qu'une chanson en ville. C'est une berceuse, elle ne s'arrête jamais, et elle a endormi tout le monde. Onze musiciens interdits traversent trois quartiers pour la réveiller.

Un tour dure quatre temps. On a cinq cartes en main, chacune coûte des temps, et dépenser les quatre joue une mesure complète. Chaque carte ajoute une couche au morceau du combat. À la victoire, le morceau entier se joue.

<p align="center">
<img src="docs/images/fight.jpg" alt="Un combat, avec cinq cartes en main et quatre temps à dépenser" width="31%">
<img src="docs/images/champions.jpg" alt="Choix d'un champion" width="31%">
<img src="docs/images/story.jpg" alt="Une page de la bande dessinée d'un champion" width="31%">
</p>

## Onze champions, onze sons

| Champion | Genre | Sa façon de se battre |
|---|---|---|
| Rasp | Grunge | Les cartes calmes chargent le larsen, puis tout sort d'un coup |
| Keena | Gothique | Brûle ses propres cartes pour agrandir son chœur |
| Lathe | Industriel | Les cartes tournent en boucle et se rejouent comme un moteur |
| Bodge | Punk | Un petit paquet, cassé et reconstruit pendant la partie |
| Rally | Hardcore | Joue avec la foule et le pit |
| Mend | Metalcore | Enchaîne les cartes dans l'ordre, puis lâche un breakdown |
| Fray | Emo | Change la Voix perdue en chagrin, et le rend en criant |
| Tarry | Trip-hop | Les cartes attendent dans le ciel et tombent un tour plus tard |
| Crank | Nu metal | Échantillonne le prochain coup de l'ennemi et le lui rejoue |
| Pager | Electronicore | Branche des effets dans un rack |
| Silt | Doom | Ensevelit les ennemis sous la vase jusqu'à les immobiliser |

Chacun a son paquet de cartes, son histoire en bande dessinée, son boss et deux défis.

![Six illustrations de cartes, à l'encre avec une touche de couleur](docs/images/cards.png)

## Comment c'est construit

Les règles vivent dans [`Assets/Scripts/Engine`](Assets/Scripts/Engine), environ 14 000 lignes de C# qui ne connaissent pas Unity. L'écran montre seulement ce que le moteur dit avoir joué.

```mermaid
flowchart LR
    W["Prototype web<br>JavaScript"] -- "parties enregistrées" --> T["Traces dorées"]
    T -- "rejouées ligne à ligne" --> E["Moteur C#<br>cartes, carte, ennemis"]
    E --> S["Simulateur<br>robots, équilibrage"]
    E --> U["Unity<br>combat, BD, son"]
    U --> A["Application Android"]
```

- **Un portage qui se vérifie.** Le jeu a commencé en prototype web. Les deux versions partagent le même générateur aléatoire, et les tests C# rejouent des combats et des parties entières enregistrés en JavaScript. Une seule carte différente fait échouer le test.
- **Un équilibrage avec des robots.** Un simulateur joue des milliers de parties pour comparer les champions et les ennemis. Les résultats sont dans [`docs`](docs/simulation-ennemis.md).
- **Une musique en couches.** Chaque champion a des boucles qui démarrent et s'arrêtent avec les cartes jouées, sur le même tempo.
- **Plus de 1 400 tests** couvrent les règles, les champions, la carte, la boutique et les écrans.

![Un van en ruine et un haut-parleur dans les badlands](docs/images/badlands.jpg)

| Dossier | Contenu |
|---|---|
| `Assets/Scripts/Engine` | Règles, champions, carte et simulateur |
| `Assets/Scripts/Game` | Écrans, son et sauvegardes |
| `Assets/Scripts/ServicesAndroid` | Publicités, achats, consentement et statistiques |
| `Assets/Tests` | Tests et traces dorées |
| `tools/golden` | Scripts qui enregistrent les traces |

## Ouvrir le projet

1. Installer Unity 6000.0.85f2 avec la prise en charge d'Android.
2. Ouvrir le dossier, puis lancer `Assets/Scenes/Main.unity`.

Les réglages de l'application publiée (Firebase, AdMob, signature) ne sont pas dans ce dépôt. Une construction Android demande les vôtres.

## Crédits et droits

Game design, histoire et code : Léïa Percherancier. Voix et musique : faites avec ElevenLabs. Polices : Anton, Special Elite et Permanent Marker.

Ce dépôt montre comment un jeu publié est fait. Il n'a pas de licence libre : le code se lit librement ; pour réutiliser quoi que ce soit, dessins, personnages et musique compris, me demander avant.
