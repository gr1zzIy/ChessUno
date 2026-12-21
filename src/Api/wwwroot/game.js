const $ = (id) => document.getElementById(id);
const pieces = {
  P: 'M17 35Q22 27 20 21A8 8 0 1 1 28 21Q26 27 31 35Z M14 35H34L37 41H11Z',
  N: 'M11 36Q25 27 22 20L13 26L6 22L17 10L16 4L23 8Q39 8 38 36Z M10 36H39L41 41H8Z M18 15h1',
  B: 'M13 35L19 29Q10 20 24 6Q38 20 29 29L35 35Z M24 19L30 12 M17 29H31 M10 36H38L40 41H8Z',
  R: 'M10 7H16V13H21V7H27V13H32V7H38V18L33 22V34H15V22L10 18Z M15 22H33 M12 34H36L39 41H9Z',
  Q: 'M13 32L6 11L17 21L16 8L24 19L32 8L31 21L42 11L35 32Z M14 31H34L38 41H10Z M12 36H36',
  K: 'M24 4V14 M19 8H29 M15 33Q1 11 20 16L24 13L28 16Q47 11 33 33Z M24 14V27 M14 32H34L38 41H10Z M13 36H35',
};
function icon(piece) {
  const light = piece === piece.toUpperCase();
  return (
    '<svg viewBox="0 0 48 48" aria-hidden="true"><path d="' +
    pieces[piece.toUpperCase()] +
    '" stroke-linejoin="round" stroke-linecap="round" stroke-width="2" fill="' +
    (light ? '#fff9e8' : '#182521') +
    '" stroke="' +
    (light ? '#1a3026' : '#07100d') +
    '"/></svg>'
  );
}
$('hero').innerHTML = icon('n');
let room,
  selected,
  cursor = null,
  online = [],
  timer;
const colors = { Coral: 'Корал', Azure: 'Лазур', Mint: 'М’ята', Gold: 'Золото' };
const effects = { Number: 'Серія', Skip: 'Блок', Reverse: 'Обмін', Wild: 'Джокер', PlusTwo: '+2', PlusFour: '+4' };
const symbols = { Skip: '⊘', Reverse: '⇄', Wild: '✦', PlusTwo: '+2', PlusFour: '+4' };
function report(error) {
  $('toast').textContent = error.message || String(error);
  $('toast').hidden = false;
  clearTimeout(timer);
  timer = setTimeout(() => ($('toast').hidden = true), 4500);
}
$('rules').onclick = () => $('help').showModal();
$('entry').onsubmit = async (e) => {
  e.preventDefault();
  const code = $('code').value.trim().toUpperCase();
  if (e.submitter === $('join') && !/^[A-Z2-9]{8}$/.test(code))
    return report('Перевір код кімнати.');
  $('create').disabled = $('join').disabled = true;
  try {
    await enter($('nickname').value, e.submitter === $('join') ? code : null);
  } catch (error) {
    report(error);
  } finally {
    $('create').disabled = $('join').disabled = false;
  }
};
$('copy').onclick = async () => {
  try {
    await navigator.clipboard.writeText(room.code);
    report('Код скопійовано');
  } catch {
    prompt('Скопіюй код', room.code);
  }
};
$('leave').onclick = () => {
  if (!confirm('Доступ з цієї вкладки буде втрачено. Якщо не повернутися протягом 10 секунд після розриву зв’язку, партію буде програно. Вийти?')) return;
  sessionStorage.removeItem(key);
  location.reload();
};
$('resign').onclick = () => {
  if (confirm('Здатися в цій партії?')) send('resign');
};
$('rematch').onclick = () => send('rematch');
for (const button of $('choices').children)
  button.onclick = () => { if (cursor === null) send('choose', null, button.dataset.action); };

// Історія працює локально. Новий стан надходить у room незалежно від вибраної позиції.
function seek(index) {
  if (!room?.game || $('promote').open) return;
  const n = room.game.history.length;
  cursor = index === null || index > n ? null : Math.max(0, index);
  selected = null;
  refreshBoard();
}
$('first').onclick = () => seek(0);
$('back').onclick = () => seek((cursor ?? room.game.history.length) - 1);
$('next').onclick = () => seek(cursor + 1);
$('live').onclick = $('end').onclick = () => seek(null);
document.addEventListener('keydown', e => {
  if (!room?.game || document.querySelector('dialog[open]') || e.altKey || e.metaKey || e.ctrlKey) return;
  const id = { ArrowLeft: 'back', ArrowRight: 'next', Home: 'first', End: 'end' }[e.key];
  if (id) { e.preventDefault(); $(id).click(); }
});
function showOnline(ids) {
  online = ids;
  if (!room) return;
  $('online').textContent = !ids.includes(room.you)
    ? 'Відновлення зв’язку…'
    : ids.includes(1 - room.you)
      ? '● На зв’язку'
      : '○ Поза мережею';
}

function render(data) {
  if (room?.game?.round !== data.game?.round) cursor = null;
  room = data;
  updateClocks(data);
  selected = null;
  $('promote').close();
  $('lobby').hidden = true;
  $('leave').hidden = false;
  $('invite').textContent = data.code;
  const g = data.game;
  $('waiting').hidden = !!g;
  $('table').hidden = !g;
  if (!g) return;
  const me = data.players.find((p) => p.number === data.you);
  const other = data.players.find((p) => p.number !== data.you);
  $('me').textContent = me.nickname + (me.white ? ' · Білі' : ' · Чорні');
  $('opponent').textContent = other.nickname;
  $('count').textContent = other.white ? 'Білі' : 'Чорні';
  $('room').textContent = 'КІМНАТА · ' + data.code;
  $('round').textContent = 'Партія №' + g.round;
  $('resign').hidden = !!g.result;
  $('rematch').hidden = !g.result;
  $('rematch').disabled = me.wantsRematch;
  $('rematch').textContent = me.wantsRematch
    ? 'Очікуємо суперника'
    : other.wantsRematch
      ? 'Прийняти реванш'
      : 'Запропонувати реванш';
  $('log').replaceChildren(
    ...g.history.map((turn, index) => {
      const line = document.createElement('button');
      line.onclick = () => seek(index + 1);
      line.textContent =
        index +
        1 +
        (turn.white ? '  ○  ' : '  ●  ') +
        (turn.move || 'Пропуск') +
        (turn.check ? '+' : '') +
        ' · ' +
        (!turn.card ? 'Захист' : turn.card.effect === 'Wild' ? '✦ ' + effects[turn.effect] : label(turn.card));
      return line;
    }),
  );
  $('log').scrollTop = $('log').scrollHeight;
  showOnline(online);
  refreshBoard();
}

function resultText(result) {
  const [side, reason] = result.split(':');
  const reasons = {
    disconnect: 'зв’язок не відновлено',
    timeout: 'час вичерпано',
    mate: 'мат',
    resign: 'здача',
    material: 'брак матеріалу',
    repeat: 'три повтори',
    fifty: '50 ходів',
    stalemate: 'пат',
  };
  return (
    { white: 'Білі виграли', black: 'Чорні виграли', draw: 'Нічия' }[side] + ' · ' + reasons[reason]
  );
}

function label(c) {
  return colors[c.color] + ' · ' + (c.effect === 'Number' ? c.number : effects[c.effect]);
}

const initialBoard = 'RNBQKBNRPPPPPPPP................................pppppppprnbqkbnr';
const names = { P: 'Пішак', N: 'Кінь', B: 'Слон' };
function refreshBoard() {
  const g = room.game;
  const replay = cursor !== null;
  const n = g.history.length;
  const frame = replay ? g.history[cursor - 1] : null;
  const me = room.players.find(p => p.number === room.you);
  const white = replay ? (me.white !== g.swapped) !== (frame?.swapped ?? false) : me.white;
  $('me').textContent = me.nickname + (white ? ' · Білі' : ' · Чорні');
  $('count').textContent = white ? 'Чорні' : 'Білі';
  $('first').disabled = $('back').disabled = (cursor ?? n) === 0;
  $('end').disabled = $('next').disabled = $('live').disabled = !replay;
  $('live').textContent = replay ? 'До партії · ' + cursor + '/' + n : 'Наживо · ' + n;
  $('resign').disabled = replay;
  $('rematch').disabled = replay || me.wantsRematch;
  for (const row of $('log').children) row.classList.remove('current');
  const current = $('log').children[(cursor ?? n) - 1];
  if (current) {
    current.classList.add('current');
    $('log').scrollTop = current.offsetTop - $('log').clientHeight / 2;
  } else $('log').scrollTop = 0;
  if (replay) {
    $('turn').textContent = 'Перегляд · ' + cursor + ' / ' + n;
    $('top').replaceChildren();
    $('hint').textContent = current?.textContent || 'Початкова позиція';
    $('choices').hidden = $('material').hidden = true;
    $('progress').textContent = 'Лише перегляд';
    $('stock').textContent = '';
    $('steps').replaceChildren();
    $('event').textContent = 'Щоб продовжити гру, натисни «До партії».';
  } else {
    $('turn').textContent = g.result ? resultText(g.result) :
      (g.whiteTurn === me.white ? 'Твій хід' : 'Хід суперника') + (g.check ? ' · Шах!' : '');
    showCard();
  }
  board();
}

function showCard() {
  const g = room.game;
  const c = g.top;
  $('top').replaceChildren();
  if (c) {
    const face = document.createElement('div');
    face.className = 'card ' + c.color;
    const symbol = document.createElement('strong');
    symbol.textContent = symbols[c.effect] ?? c.number;
    face.append(colors[c.color], symbol, c.effect.startsWith('Plus') ? 'Бонус' : effects[c.effect]);
    $('top').append(face);
  }
  const action = g.choice || c?.effect || 'Defense';
  const mine = room.players.find(p => p.number === room.you).white === g.whiteTurn;
  $('choices').hidden = !!g.result || !mine || action !== 'Wild';
  const drops = Object.keys(names).filter(k => g.options.some(m => m.startsWith(k + '@')));
  $('material').hidden = drops.length === 0;
  $('material').replaceChildren(...drops.map(k => {
    const button = document.createElement('button');
    button.innerHTML = icon(g.whiteTurn ? k : k.toLowerCase());
    button.append(names[k] + ' · ' + (k === 'P' ? 1 : 3));
    button.classList.toggle('primary', selected === k + '@');
    button.onclick = () => {
      selected = selected === k + '@' ? null : k + '@';
      showCard();
      board();
    };
    return button;
  }));
  $('progress').textContent = g.result ? 'Кінець партії' : action === 'Wild' ? 'Вибір дії' : 'Залишилось ходів · ' + g.remaining + ' з ' + g.total;
  $('stock').textContent = 'Колода · ' + g.stock;
  $('steps').replaceChildren(...Array.from({length: g.result || action === 'Wild' ? 0 : g.total}, (_, i) => {
    const bar = document.createElement('i');
    if (i < g.remaining) bar.className = 'live';
    return bar;
  }));
  $('hint').textContent = g.result ? 'Партію завершено.' : selected?.endsWith('@') ? 'Натисни на підсвічену клітинку, щоб додати фігуру.' : {
    Number: 'Ходи будь-якими фігурами. Шах завершить серію.',
    Skip: 'Після ходу без шаху суперник пропустить чергу.',
    Reverse: 'Сторони вже змінено. Один хід за новий колір.',
    PlusTwo: 'Додай пішака на своїй половині або зроби звичайний хід.',
    PlusFour: 'Додай коня, слона чи пішака на своїй половині або зроби звичайний хід.',
    Wild: mine ? 'Обери дію. Вибір одразу набуде чинності.' : 'Суперник обирає дію.',
    Defense: 'Один хід для захисту від шаху. Карта не відкривається.'
  }[action];
  const last = g.history.at(-1);
  $('event').textContent = g.result || g.check ? '' : action === 'Reverse' ?
    'Тепер ти граєш ' + (room.players.find(p => p.number === room.you).white ? 'білими.' : 'чорними.') :
    last?.effect === 'Pass' ? 'Випав 0. ' + (last.white ? 'Білі' : 'Чорні') + ' пропустили чергу.' :
    last?.effect === 'Skip' ? 'Блок спрацював. Відкрито нову карту.' : '';
}

function board() {
  const g = room.game;
  const replay = cursor !== null;
  const frame = replay ? g.history[cursor - 1] : g.history.at(-1);
  const me = room.players.find(p => p.number === room.you);
  const white = replay ? (me.white !== g.swapped) !== (frame?.swapped ?? false) : me.white;
  const position = replay ? frame?.board ?? initialBoard : g.board;
  const options = replay ? [] : g.options;
  const last = frame?.move.slice(0, 4) || '';
  const cells = [];
  for (let i = 0; i < 64; i++) {
    const index = white ? i ^ 56 : i ^ 7;
    const file = index % 8,
      rank = Math.floor(index / 8);
    const square = 'abcdefgh'[file] + (rank + 1);
    const cell = document.createElement('button');
    const piece = position[index];
    cell.setAttribute('aria-label', square + ' ' + piece);
    cell.className = (file + rank) % 2 ? 'light' : 'dark';
    if (last.slice(0, 2) === square || last.slice(2) === square) cell.classList.add('last');
    if (square === selected) cell.classList.add('selected');
    if ((replay ? frame?.check : g.check) && piece === ((replay ? !frame.white : g.whiteTurn) ? 'K' : 'k')) cell.classList.add('check');
    if (piece !== '.') cell.innerHTML = icon(piece);
    if (!(i % 8)) cell.dataset.rank = rank + 1;
    if (i >= 56) cell.dataset.file = square[0];
    const targets = options.filter((o) => o.startsWith(selected + square));
    const source = options.some((o) => o.startsWith(square));
    if (targets.length) cell.classList.add('target');
    if (source && !selected) cell.classList.add('source');
    if (!replay) cell.onclick = () => {
      if (targets.length === 1) return send('move', targets[0]);
      if (targets.length > 1) return promote(targets);
      selected = source && selected !== square ? square : null;
      showCard();
      board();
    };
    cells.push(cell);
  }
  $('board').replaceChildren(...cells);
}
function promote(options) {
  const dialog = $('promote');
  dialog.querySelector('div').replaceChildren(
    ...options.map((o) => {
      const button = document.createElement('button');
      button.textContent = { q: 'Ферзь', n: 'Кінь', r: 'Тура', b: 'Слон' }[o[4]];
      button.onclick = () => {
        dialog.close();
        send('move', o);
      };
      return button;
    }),
  );
  dialog.showModal();
}
if (session?.code) {
  $('lobby').hidden = true;
  $('leave').hidden = false;
  $('waiting').hidden = false;
  $('invite').textContent = session.code;
  refresh().catch(report);
  connect().catch(report);
}
