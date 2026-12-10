/**
 * Exporte des traces de runs complètes du moteur JS du prototype (lecture seule) vers
 * Assets/Tests/Engine/Golden/run-traces.json. RunGoldenTests.cs rejoue les mêmes runs en C# et compare ligne à ligne.
 *
 * Usage : node tools/golden/golden-runs.mjs [chemin du dossier proto]
 * Le bot de combat est celui de golden.mjs ; le choix de récompense et de feu de camp vient du même générateur de bot.
 * Il doit rester identique à RunGoldenTests.cs.
 */
import { writeFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const protoRoot = resolve(process.argv[2] ?? join(here, '..', '..', '..', 'roguelike-cartes', 'proto'));
const engine = (file) => import(pathToFileURL(join(protoRoot, 'src', 'engine', file)).href);

const { Run } = await engine('run.js');
const { Rng } = await engine('rng.js');

const OUT_FILE = join(here, '..', '..', 'Assets', 'Tests', 'Engine', 'Golden', 'run-traces.json');
const CHAMPION_IDS = ['rasp', 'keena', 'lathe', 'bodge', 'mend', 'rally', 'fray', 'tarry', 'crank', 'pager'];
const RUNS_PER_CHAMPION = 12;
const MAX_STEPS = 400;
const MAX_TURNS = 60;
const BOT_SEED_OFFSET = 1000;
const EARLY_END_ONE_IN = 6;
const REWARD_SKIP_ONE_IN = 4;
const REST_ONE_IN = 2;
const BUY_ONE_IN = 2;
const PIECE_ONE_IN = 4;
const PIECE_MIN_DECK = 7;
const SAFE_VOICE = 300;
const DEFAULT_VOICE = 60;

const eventsText = (events) => events.map((e) => `${e.type}|${e.text ?? ''}`).join(';');

/** Choisit l'action de combat suivante ; même algorithme que golden.mjs. */
function nextAction(combat, mode, botRng) {
  const snap = combat.snapshot();
  if (snap.state === 'choosing') {
    const options = snap.choice.options;
    return { kind: 'choose', uid: options[mode === 'greedy' ? 0 : botRng.int(options.length)] };
  }
  const playable = snap.hand.filter((c) => c.playable);
  if (playable.length === 0) return { kind: 'end' };
  if (mode === 'greedy') return { kind: 'play', card: playable[0], enemy: snap.enemies[0] };
  if (botRng.int(EARLY_END_ONE_IN) === 0) return { kind: 'end' };
  const card = playable[botRng.int(playable.length)];
  const enemy = snap.enemies[botRng.int(snap.enemies.length)];
  return { kind: 'play', card, enemy };
}

const status = (r) => (r.ok ? 'ok' : `fail:${r.reason}`);
const brief = (action, r, combat) => `${action} -> ${status(r)} | ${eventsText(r.events)} | ${combat.state} t${combat.turn} v${combat.voice}`;

function playFight(run, mode, botRng, lines) {
  const combat = run.combat;
  lines.push(`fight ${run.fight} ${run.encounters[run.fight].join(',')} v${run.voice} deck ${run.deck.map((c) => `${c.uid}:${c.id}`).join(',')}`);
  lines.push(`open -> ${eventsText(combat.openingEvents)}`);
  for (let step = 0; step < MAX_STEPS && !combat.result && combat.turn <= MAX_TURNS; step++) {
    const action = nextAction(combat, mode, botRng);
    if (action.kind === 'choose') lines.push(brief(`choose ${action.uid}`, combat.choose(action.uid), combat));
    else if (action.kind === 'play') lines.push(brief(`play ${action.card.uid} ${action.enemy.uid}`, combat.playCard(action.card.uid, action.enemy.uid), combat));
    else {
      lines.push(brief('end', combat.endTurn(), combat));
      if (combat.result) continue;
      lines.push(brief('enemies', combat.enemyPhase(), combat));
      if (combat.result) continue;
      lines.push(brief('start', combat.startTurn(), combat));
    }
  }
  if (!combat.result) return false;
  run.finishCombat();
  lines.push(`finish ${combat.result} v${run.voice} stage ${run.stage} smashed ${run.smashedIds.join(',')}`);
  return true;
}

function playReward(run, botRng, lines) {
  lines.push(`rewards ${run.rewards.join(',')}`);
  const pick = botRng.int(run.rewards.length + REWARD_SKIP_ONE_IN) < run.rewards.length ? botRng.int(run.rewards.length) : null;
  const cardId = pick === null ? null : run.rewards[pick];
  lines.push(`pick ${cardId ?? '-'} -> ${run.pickReward(cardId)}`);
}

function playShop(run, botRng, lines) {
  lines.push(`shop gold ${run.gold} stock ${run.shopStock.map((s) => `${s.id}:${s.price}${s.ally ? ':ally' : ''}`).join(',')}`);
  for (const item of run.shopStock) {
    if (botRng.int(BUY_ONE_IN) === 0) lines.push(`buy ${item.id} -> ${run.buy(item.id)} gold ${run.gold}`);
  }
  if (run.deck.length >= PIECE_MIN_DECK && botRng.int(PIECE_ONE_IN) === 0) {
    const uid = run.deck[botRng.int(run.deck.length)].uid;
    lines.push(`piece ${uid} -> ${run.sellPiece(uid)} gold ${run.gold} deck ${run.deck.length}`);
  }
  lines.push(`leaveShop -> ${run.leaveShop()}`);
}

function playCampfire(run, botRng, lines) {
  if (botRng.int(REST_ONE_IN) === 0) {
    lines.push(`rest -> ${run.rest()} v${run.voice}`);
  } else {
    const uid = run.deck[botRng.int(run.deck.length)].uid;
    lines.push(`rehearse ${uid} -> ${run.rehearse(uid)} deck ${run.deck.length}`);
  }
  lines.push(`leave -> ${run.leaveCampfire()}`);
}

function runScenario(championId, index) {
  const seed = index + 1;
  const mode = index % 2 === 0 ? 'random' : 'greedy';
  const botSeed = seed + BOT_SEED_OFFSET;
  const botRng = new Rng(botSeed);
  const startVoice = index % 3 === 0 ? DEFAULT_VOICE : SAFE_VOICE;
  const run = new Run({ seed, champion: championId, startVoice });
  const lines = [`encounters ${run.encounters.map((f) => f.join(',')).join(' / ')}`];
  let finished = true;
  while (run.stage !== 'end' && finished) {
    if (run.stage === 'combat') finished = playFight(run, mode, botRng, lines);
    else if (run.stage === 'reward') playReward(run, botRng, lines);
    else if (run.stage === 'shop') playShop(run, botRng, lines);
    else playCampfire(run, botRng, lines);
  }
  const result = finished ? run.result : 'unfinished';
  lines.push(`end ${result} v${run.voice} deck ${run.deck.map((c) => `${c.uid}:${c.id}`).join(',')} smashed ${run.smashedIds.join(',')} bars ${run.barCount}`);
  lines.push(`track ${run.track.map((t) => `${t.fight}:${t.kind}`).join(',')}`);
  return { name: `${championId}-run-${seed}`, seed, champion: championId, mode, botSeed, voice: startVoice, result, lines };
}

const scenarios = CHAMPION_IDS.flatMap((id) => Array.from({ length: RUNS_PER_CHAMPION }, (_, i) => runScenario(id, i)));
writeFileSync(OUT_FILE, `${JSON.stringify({ source: 'roguelike-cartes/proto/src/engine/run.js', scenarios }, null, 1)}\n`);
const results = scenarios.reduce((acc, s) => ({ ...acc, [s.result]: (acc[s.result] ?? 0) + 1 }), {});
console.log(`runs : ${scenarios.length} scénarios, ${scenarios.reduce((n, s) => n + s.lines.length, 0)} lignes`, results);
