const clockField = id => document.getElementById(id);
const mode = clockField('mode');
const preset = clockField('preset');
const groups = [
  ['Куля', [10, 15, 30, 45, 60, 90, 120], [[30, 1], [60, 1], [60, 2], [120, 1]]],
  ['Бліц', [180, 240, 300, 360, 420, 480, 540], [[60, 5], [120, 2], [180, 1], [180, 2], [240, 2], [240, 4], [300, 3], [300, 5]]],
  ['Рапід', [600, 900, 1200, 1500, 1800, 2700, 3600],
    [[120, 12], [600, 5], [600, 10], [900, 10], [1200, 10], [1500, 10], [1800, 20], [2700, 45], [3600, 60]]]
];
function duration(seconds) {
  return [seconds >= 60 ? Math.floor(seconds / 60) + ' хв' : '', seconds % 60 ? seconds % 60 + ' с' : ''].filter(Boolean).join(' ');
}
function configureTime() {
  const custom = preset.value === 'custom' && mode.value !== 'off';
  clockField('custom').hidden = !custom;
  clockField('bonusLabel').hidden = mode.value !== 'game';
  for (const input of clockField('custom').querySelectorAll('input'))
    input.disabled = !custom || (input.id === 'bonus' && mode.value !== 'game');
  clockField('timeHelp').textContent = {
    move: 'Час поновлюється після кожного ходу в серії.',
    game: 'Кожен має свій час. Число після + додається в секундах за кожен хід.',
    off: 'Гра без обмеження часу.'
  }[mode.value];
}
function listTimes() {
  preset.replaceChildren();
  clockField('presetLabel').hidden = mode.value === 'off';
  for (const [label, plain, increments] of groups) {
    const group = document.createElement('optgroup');
    group.label = label;
    const entries = plain.map(s => [s, 0]);
    if (mode.value === 'game') entries.push(...increments);
    for (const [seconds, bonus] of entries.sort((a,b) => a[0] - b[0])) {
      const name = bonus ? (seconds % 60 ? duration(seconds) : seconds / 60) + '+' + bonus : duration(seconds);
      group.append(new Option(label + ' · ' + name, seconds + ':' + bonus));
    }
    preset.append(group);
  }
  preset.append(new Option('Власний час', 'custom'));
  preset.value = mode.value === 'game' ? '300:0' : '60:0';
  configureTime();
}
mode.onchange = listTimes;
preset.onchange = configureTime;
listTimes();

function clockSettings() {
  if (mode.value === 'off') return { baseSeconds: 0, increment: 0, perMove: false };
  const perMove = mode.value === 'move';
  const [baseSeconds, increment] = preset.value === 'custom'
    ? [Number(clockField('minutes').value) * 60 + Number(clockField('seconds').value),
       perMove ? 0 : Number(clockField('bonus').value)]
    : preset.value.split(':').map(Number);
  if (baseSeconds < 1 || baseSeconds > 86400) throw new Error('Введи час від 1 секунди до 24 годин.');
  return { baseSeconds, increment, perMove };
}

let clockState, reconnectState;
function updateClocks(data) {
  const c = data.clock;
  const label = !c.baseSeconds ? 'Без часу' : (c.perMove ? 'На хід · ' : 'На партію · ') +
    duration(c.baseSeconds) + (c.increment ? ' + ' + c.increment + ' с' : '');
  clockField('timeLabel').textContent = clockField('waitTime').textContent = label;
  clockState = data.game && c.baseSeconds ? {
    c, you: data.you, end: performance.now() + (Date.parse(c.deadlineUtc) - Date.parse(c.serverUtc))
  } : null;
  const deadlines = c.reconnectUntilUtc.map(t => t ? Date.parse(t) : Infinity);
  const first = Math.min(...deadlines);
  reconnectState = Number.isFinite(first) ? {
    mine: deadlines[data.you] === first,
    end: performance.now() + first - Date.parse(c.serverUtc)
  } : null;
  for (const id of ['board', 'choices', 'material', 'resign'])
    clockField(id).inert = !!reconnectState;
  tickClocks();
}

function tickClocks() {
  const banner = clockField('reconnect');
  banner.hidden = !reconnectState;
  if (reconnectState) {
    const seconds = Math.max(0, Math.ceil((reconnectState.end - performance.now()) / 1000));
    banner.textContent = (reconnectState.mine ? 'Відновлення зв’язку' : 'Очікуємо суперника') +
      ' · ' + seconds + ' с · Годинник зупинено';
  }
  for (const id of ['myClock', 'theirClock']) {
    const el = clockField(id);
    el.hidden = !clockState;
    if (!clockState) continue;
    const { c, you, end } = clockState;
    const seat = id === 'myClock' ? you : 1 - you;
    const active = seat === c.activeSeat;
    const ms = Math.max(0, active ? end - performance.now() : c.banks[seat]);
    const seconds = Math.ceil(ms / 1000);
    el.textContent = String(Math.floor(seconds / 60)).padStart(2, '0') + ':' + String(seconds % 60).padStart(2, '0');
    el.classList.toggle('running', active);
    el.classList.toggle('urgent', active && seconds <= 10);
  }
}
setInterval(tickClocks, 200);
