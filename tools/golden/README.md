# Traces dorées du moteur

`golden.mjs` importe le moteur JS du prototype (`roguelike-cartes/proto/src/engine`, en lecture seule), joue 40 combats par champion (Rasp, Keena, Lathe, Bodge, Mend, Rally) à graine fixe avec un bot déterministe, et écrit `Assets/Tests/Engine/Golden/<champion>-traces.json`.

```powershell
node tools/golden/golden.mjs [chemin du dossier proto]
```

- Une ligne par action : `action -> statut | événements | mesure | état du combat`.
- Bot `greedy` : première carte jouable sur le premier ennemi. Bot `random` : carte, cible et fin de tour tirées avec le `Rng` du moteur (`botSeed`).
- Les scénarios font varier la graine, le deck (départ du champion plus 0 à 8 récompenses), le groupe d'ennemis (3 tables) et la Voix de départ (60 ou 200).
- Le format des lignes et l'algorithme du bot sont dupliqués dans `GoldenTraceTests.cs` : modifier l'un oblige à modifier l'autre.
- Les champs propres au champion (clés de `player` hors socle, de `champion` hors `id`) finissent le digest, triés, après ` | ex `. Vide pour Rasp. Un tableau s'écrit `[a;b]`, un objet `{clé=valeur,...}` à clés triées, null `null`.
- Régénérer le JSON après tout changement du moteur JS, puis relancer les tests EditMode.

## Runs complètes

`node tools/golden/golden-runs.mjs` écrit `Assets/Tests/Engine/Golden/run-traces.json` : 6 champions × 12 runs jouées de bout en bout sur `run.js` (combats, récompenses, feu de camp, piste). Le bot de combat est celui de `golden.mjs`. Le choix de récompense et de feu de camp tire dans le même générateur de bot : `RunGoldenTests.cs` doit l'imiter ligne à ligne. Une ligne de combat tient en `action -> statut | événements | état tour Voice`, les lignes de run décrivent encounters, rewards, pick, rest ou rehearse, finish, end et track.
