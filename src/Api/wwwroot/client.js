const key = 'chessuno';
let session = JSON.parse(sessionStorage.getItem(key) || 'null');
let hub;
let version = -1;

async function request(path, body) {
  const response = await fetch('/api/rooms' + path, {
    method: body ? 'POST' : 'GET',
    cache: 'no-store',
    headers: { Authorization: 'Bearer ' + session.token, 'Content-Type': 'application/json' },
    body: body ? JSON.stringify(body) : undefined,
  });
  const data = await response.json().catch(() => ({}));
  if (!response.ok) throw new Error(data.detail || 'Помилка запиту ' + response.status);
  return data;
}

// REST і SignalR можуть принести той самий знімок у різному порядку.
function accept(data) {
  if (data.version <= version) return;
  version = data.version;
  render(data);
}

async function refresh() {
  if (session?.code) accept(await request('/' + session.code));
}

async function connect() {
  if (!session?.code) return;
  hub = new signalR.HubConnectionBuilder()
    .withUrl('/hub/rooms')
    .withAutomaticReconnect([0, 500, 1000, 1500, 2000, 2000, 2000])
    .build();
  hub.keepAliveIntervalInMilliseconds = 2000;
  hub.serverTimeoutInMilliseconds = 6000;
  hub.on('Changed', (v) => {
    if (v > version) refresh().catch(report);
  });
  hub.on('Online', showOnline);
  hub.onreconnecting(() => showOnline([]));
  async function subscribe() {
    await hub.invoke('Watch', session.code, session.token);
    await refresh();
  }
  hub.onreconnected(() => subscribe().catch(() => hub.stop()));
  hub.onclose(() => {
    showOnline([]);
    setTimeout(start, 1000);
  });
  async function start() {
    try {
      await hub.start();
      await subscribe();
    } catch {
      if (hub.state === 'Disconnected') setTimeout(start, 1000);
      else await hub.stop();
    }
  }
  await start();
}

// Добираємо пропущені зміни навіть після короткої втрати мережі.
setInterval(() => {
  if (!document.hidden) refresh().catch(report);
}, 15000);

async function enter(nickname, code) {
  if (!session) {
    // Для двох незалежних вкладок потрібні різні гостьові токени.
    const response = await fetch('/api/auth/token', { method: 'POST', cache: 'no-store' });
    if (!response.ok) throw new Error('Не вдалося отримати токен гравця.');
    const { accessToken } = await response.json();
    session = { token: accessToken };
  }
  const data = await request(code ? '/' + encodeURIComponent(code) + '/join' : '/', code ? { nickname } : { nickname, ...clockSettings() });
  session.code = data.code;
  sessionStorage.setItem(key, JSON.stringify(session));
  accept(data);
  connect().catch(report);
}

let busy = false;
async function send(type, move, choice) {
  if (busy) return;
  busy = true;
  try {
    accept(await request('/' + session.code + '/commands', { version, type, move, choice }));
  } catch (e) {
    report(e);
    await refresh().catch(report);
  } finally {
    busy = false;
  }
}
