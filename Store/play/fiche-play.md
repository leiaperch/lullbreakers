# Publication Google Play

Textes à coller dans la Play Console, section par section. Le jeu est en anglais, donc la fiche par défaut est en anglais (`en-US`).

Relevés faits dans le projet le 2026-12-13 :

- Package : `com.altaxia.lullbreakers`, version 1.0, code de version 1, Unity 6000.0.51f1 (SDK Android jusqu'à l'API 36).
- Pubs : AdMob, uniquement en vidéo avec récompense (`RewardedAd`), avec les identifiants de test de Google (`AdMobIds.TestRewardedUnitId`).
- Achats : trois packs de cassettes, `lb_coins_small` (100), `lb_coins_medium` (550) et `lb_coins_large` (1200).
- Champions : Rasp et Keena sont jouables dès le départ, Silt se débloque seulement par achat, et les autres se débloquent par paliers ou avec des cassettes.
- Build : APK seulement (`BuildApk.cs` met `buildAppBundle = false`), sans keystore de signature.
- Page légale : https://lullbreaker.com/legal/#app

## 1. Fiche principale du Store

**Nom de l'appli** (30 caractères max) :

```
Lullbreaker: Music Deckbuilder
```

**Description courte** (80 caractères max) :

```
Break the city's lullaby, one bar at a time. A musical roguelike deckbuilder.
```

**Description complète** :

```
The city has one song left. It's a lullaby, it never stops, and it has put everyone to sleep.

Grab a guitar and wake them up.

Lullbreaker is a roguelike deckbuilder where every turn is a bar of music. Four beats, a hand of cards, one button: Play the bar. Your champion's track builds up as you fight, and when you win, the full song plays.

11 CHAMPIONS. 11 SOUNDS.
Grunge, goth, punk, doom, trip-hop and more. Every champion brings their own deck, their own way to fight and their own song.
• Rasp stays quiet, then turns everything up at once.
• Keena burns her own cards to raise a choir.
• Bodge plays a deck so small it fits in a pocket.
• Tarry throws cards into the night sky. They land next turn.
• Silt buries the room in sludge until nothing moves.
Six more are waiting in the badlands.

EVERY RUN IS A NEW SETLIST
Pick your fights on the map. Rest by the fire or rehearse. Haggle with Hock, who sells cards out of the trunk of his car. Lose, learn, go again.

STORIES WORTH FIGHTING FOR
Each champion has a comic-book story, a personal boss and two challenges that twist their rules. Every win puts a new poster on your wall.

FREE TO PLAY, NO FORCED ADS
Rasp and Keena are yours from the first launch. Unlock the others by playing or with cassettes. Ads only play when you choose to watch one.
```

**Ressources graphiques** (fichiers dans ce dossier) :

- Icône : `icon_512.png`.
- Image de présentation : `feature_graphic.png`.
- Captures de téléphone : `screenshot_1.png` à `screenshot_5.png`, dans cet ordre.

**Catégorie** : Jeux, Cartes. **Tags** proposés : Deck building, Roguelike, Card battler, Music.

**Coordonnées** : l'e-mail `hello@altaxia.fr` (celui de la page légale) et le site `https://lullbreaker.com`.

## 2. Contenu de l'appli

**Règles de confidentialité** : `https://lullbreaker.com/legal/#app`

**Accès aux applis** : « Toutes les fonctionnalités sont disponibles sans restriction d'accès ».

**Annonces** : oui, l'appli contient des annonces.

**Public cible** : 13-15 ans, 16-17 ans et 18 ans et plus. Ne pas cocher les tranches de moins de 13 ans, que la page légale exclut. Si la console demande si l'appli peut attirer des enfants, répondre non.

**Classification du contenu (questionnaire IARC)** :

| Question | Réponse | Pourquoi |
|---|---|---|
| Catégorie | Jeu |  |
| Violence | Oui, violence fantastique légère, sans sang | Combats contre des patrouilles et des boss, résolus par la musique, sans blessure montrée |
| Peur, horreur | Non | Les illustrations de Keena sont gothiques, sans scène d'horreur |
| Sexualité, nudité | Non |  |
| Langage grossier | Non | À vérifier si une réplique dit « damn » ou plus fort |
| Drogues, alcool, tabac | Non |  |
| Jeux d'argent | Non | Les cassettes ne s'échangent pas contre de l'argent et ne se misent pas |
| Interactions entre utilisateurs | Non | Pas de chat ni de multijoueur |
| Partage de position | Non |  |
| Achats numériques | Oui | Packs de cassettes |

**Sécurité des données** :

| Rubrique | Réponse |
|---|---|
| L'appli collecte ou partage des données | Oui (SDK AdMob, Firebase Analytics, TikTok) |
| Création de compte | Aucune : « Mon appli ne permet pas aux utilisateurs de créer un compte » |
| Chiffrement en transit | Oui |
| Suppression des données sur demande | Pas de compte, rien à supprimer côté serveur. Répondre que la demande n'est pas applicable, ou indiquer `hello@altaxia.fr` |
| Identifiants de l'appareil ou autres | Collectés et partagés : publicité, statistiques, prévention de la fraude |
| Position approximative | Collectée et partagée : publicité (AdMob la déduit de l'adresse IP) |
| Interactions avec l'appli | Collectées et partagées : statistiques, publicité (Firebase, TikTok) |
| Journaux de plantage, diagnostics | Collectés : statistiques |
| Historique d'achats | Collecté et partagé : statistiques, publicité (les achats et leur montant partent vers Firebase et TikTok) |
| Toutes les autres rubriques | Non |

Pour chaque donnée AdMob, la collecte n'est pas facultative et n'est pas traitée de façon éphémère. La liste suit le guide de Google pour AdMob, et il faut la recouper avec la page « Data disclosure » d'AdMob au moment de remplir.

**Autres déclarations** : pas d'appli gouvernementale, pas de fonctionnalités financières, pas de santé, pas d'actualités, pas d'identifiant publicitaire utilisé à des fins non publicitaires.

## 3. Avant la première version

1. **Vrais identifiants AdMob.** Il faut créer l'appli et le bloc d'annonces avec récompense dans AdMob, puis remplacer les identifiants de test de `AdMobIds`. Une version de production qui garde les identifiants de test n'affiche que des pubs de test et ne rapporte rien.
2. **Produits intégrés.** Créer `lb_coins_small`, `lb_coins_medium` et `lb_coins_large` dans Monétiser, Produits intégrés, avec les prix de ton choix. La console n'autorise les produits qu'après l'envoi d'un build qui contient la bibliothèque Billing.
3. **Clé de signature.** Il faut créer une clé d'importation (keystore) et la protéger d'un mot de passe que tu choisis toi-même. Play App Signing garde ensuite la clé finale.
4. **Bundle AAB.** Play n'accepte plus d'APK pour une nouvelle appli. Il faut passer `buildAppBundle` à `true`, signer avec la clé d'importation, et viser l'API 36 (installée avec Unity 6000.0.51f1).
5. **Test fermé.** Si le compte développeur est un compte personnel créé après novembre 2023, Google exige un test fermé avec 12 testeurs pendant 14 jours avant d'ouvrir la production. Un compte d'organisation en est dispensé.

## 4. Écart à corriger sur le site

La description de https://lullbreaker.com dit encore « Six exiled musicians ». Le jeu en a maintenant onze.
