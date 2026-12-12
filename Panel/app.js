(() => {
'use strict';
const VERSION = '1.0.0';

// ===================== teksty (pl / en) =====================
const I18N = {
pl: {
  login_title:'Logowanie do panelu', password:'Hasło panelu', login:'Zaloguj', logout:'Wyloguj', server:'Serwer', loading:'Ładowanie…',
  nav_overview:'Przegląd', nav_channels:'Kanały', nav_users:'Użytkownicy', nav_clients:'Klienci', nav_ranks:'Rangi', nav_log:'Dziennik', nav_settings:'Ustawienia', nav_servers:'Serwery',
  wl_title:'Panel serwerów Voxly', wl_text:'Dodaj adres panelu swojego serwera Voxly (np. https://panel.twojadomena.pl albo http://1.2.3.4:8080), żeby się zalogować. Możesz dodać kilka serwerów i przełączać je jednym kliknięciem.',
  save:'Zapisz', cancel:'Anuluj', close:'Zamknij', delete:'Usuń', edit:'Edytuj', add:'Dodaj', refresh:'Odśwież', saved:'Zapisano.', yes:'Tak', no:'Nie',
  ov_online:'Online', ov_channels:'Kanały', ov_uptime:'Czas pracy', ov_version:'Wersja', ov_ranks:'Własne rangi', ov_who:'Kto jest gdzie', ov_nobody:'pusto',
  ch_name:'Nazwa', ch_color:'Kolor', ch_users:'Osoby', ch_access:'Dostęp', ch_pwd:'Hasło', ch_add:'Dodaj kanał', ch_new:'Nowy kanał', ch_edit:'Edycja kanału',
  ch_delete_q:'Usunąć kanał „{0}”? Osoby z kanału trafią do Lobby.', ch_pwd_keep:'bez zmian', ch_pwd_remove:'usuń hasło', ch_pwd_set:'ustaw nowe hasło', ch_pwd_new:'Nowe hasło',
  ch_lobby_note:'Lobby jest zawsze otwarte dla wszystkich.', ch_has_pwd:'hasło', ch_all:'wszyscy', ch_up:'W górę', ch_down:'W dół', ch_admin_always:'Admin ma dostęp zawsze.',
  us_nick:'Nick', us_channel:'Kanał', us_rank:'Ranga', us_game:'Gra', us_address:'Adres', us_lobby:'Do Lobby', us_disconnect:'Rozłącz', us_none:'Nikt nie jest teraz online.', us_move:'Przenieś na…',
  us_disconnect_q:'Rozłączyć użytkownika „{0}”?',
  cl_nick:'Nick', cl_status:'Status', cl_online:'online', cl_offline:'offline', cl_banned:'zbanowany', cl_last:'Ostatnio', cl_rank:'Ranga', cl_all:'Wszyscy', cl_only_online:'Online', cl_only_offline:'Offline', cl_only_banned:'Zbanowani',
  cl_search:'Szukaj nicku…', cl_set_rank:'Ranga…', cl_ban:'Ban', cl_unban:'Odbanuj', cl_forget:'Usuń z rejestru', cl_disconnect:'Rozłącz', cl_ban_q:'Zbanować „{0}”?', cl_forget_q:'Usunąć „{0}” z rejestru?',
  cl_rank_title:'Ranga: {0}', cl_ca_channel:'Kanał, którym zarządza', cl_empty:'Brak klientów.',
  rk_add:'Dodaj rangę', rk_new:'Nowa ranga', rk_edit:'Edycja rangi', rk_name:'Nazwa rangi', rk_color:'Kolor plakietki', rk_perms:'Uprawnienia', rk_noperms:'bez uprawnień',
  rk_delete_q:'Usunąć rangę „{0}”? Osoby z tą rangą wrócą do User.', rk_hint:'Do 5 własnych rang. Admin zawsze ma wszystkie uprawnienia, User i Channel Admin mają stałe.',
  rk_user_d:'Bez specjalnych uprawnień.', rk_ca_d:'Zarządza jednym kanałem (nadawana osobie).', rk_admin_d:'Wszystkie uprawnienia.', rk_limit:'Osiągnięto limit własnych rang.',
  perm_enterall:'Wchodzenie do każdego kanału', perm_enterall_d:'Ignoruje listę dostępu i hasła kanałów.',
  perm_managechannels:'Zarządzanie kanałami', perm_managechannels_d:'Tworzenie, edycja, usuwanie i kolejność kanałów.',
  perm_moveusers:'Przenoszenie użytkowników', perm_moveusers_d:'Przenoszenie osób między kanałami i do Lobby.',
  perm_kick:'Rozłączanie użytkowników', perm_kick_d:'Wyrzucanie osób z serwera.',
  perm_ban:'Bany i zmiany na liście klientów', perm_ban_d:'Ban, odban i usuwanie klientów z rejestru.',
  perm_assignranks:'Nadawanie rang', perm_assignranks_d:'Nadawanie User i własnych rang, nigdy z większymi uprawnieniami niż ma nadający.',
  perm_viewclients:'Podgląd listy klientów', perm_viewclients_d:'Zakładka Klienci w programie.',
  perm_viewlog:'Podgląd dziennika', perm_viewlog_d:'Dziennik zdarzeń w programie.',
  perm_serversettings:'Ustawienia serwera', perm_serversettings_d:'Hasło serwera, limit osób, nazwa listy kanałów.',
  lg_time:'Czas', lg_nick:'Nick', lg_event:'Zdarzenie', lg_1:'wszedł na serwer', lg_2:'wyszedł z serwera', lg_3:'utrata połączenia', lg_4:'rozłączony przez administratora', lg_empty:'Brak zdarzeń.',
  se_title:'Nazwa listy kanałów', se_title_hint:'Pusta = domyślna. Widać ją w programie nad listą kanałów i na liście serwerów.', se_max:'Maksymalna liczba osób', se_pwd_enable:'Wymagaj hasła przy wejściu na serwer',
  se_pwd_new:'Nowe hasło serwera (puste = bez zmiany)', se_pwd_is_set:'Hasło serwera jest ustawione.',
  sv_name:'Nazwa', sv_url:'Adres panelu', sv_status:'Stan', sv_add:'Dodaj serwer', sv_remove:'Usuń z listy', sv_open:'Otwórz', sv_this:'ten serwer', sv_need_login:'wymaga logowania',
  sv_hint:'Dodaj panele innych serwerów Voxly (adres panelu, np. http://1.2.3.4:8080 albo https://voxly.example.com), żeby zarządzać nimi z jednego miejsca. Hasła nie są zapisywane: sesja żyje do zamknięcia karty.',
  sv_url_label:'Adres panelu serwera', sv_name_label:'Nazwa (opcjonalnie)', sv_bad_url:'Adres musi zaczynać się od http:// lub https://.',
  sv_mixed:'Ta strona jest po HTTPS, więc przeglądarka zablokuje panele po zwykłym HTTP. Użyj adresu https:// albo otwórz panel przez HTTP.',
  sv_remove_q:'Usunąć „{0}” z listy serwerów?',
  err_Unreachable:'Nie można połączyć się z {0}. Sprawdź: adres i port panelu (to port TCP z WebPanelPort w config.json, nie port UDP serwera głosowego), czy panel jest włączony (WebPanelPort > 0 i WebPanelPassword min. 8 znaków, potem restart usługi), czy serwer jest w wersji 2.7.0 lub nowszej oraz czy port TCP jest otwarty w firewallu.',
  err_NoCors:'Serwer pod {0} odpowiada, ale przeglądarka nie może odczytać odpowiedzi. To zwykle znaczy, że to nie jest adres panelu Voxly (np. port UDP serwera albo inna usługa), serwer jest starszy niż 2.7.0 albo panel jest za reverse proxy bez przekazywania nagłówków. Sprawdź adres i port.',
  err_Mixed:'Ta strona jest otwarta przez HTTPS, a {0} to zwykły HTTP, więc przeglądarka blokuje połączenie. Użyj adresu https:// (reverse proxy z certyfikatem) albo otwórz tę stronę lokalnie (index.html z dysku, http://127.0.0.1).',
  err_LocalOnly:'Panel tego serwera słucha tylko lokalnie (WebPanelBind = 127.0.0.1 w config.json), więc nie przyjmie połączenia z innego komputera. Użyj tunelu SSH (ssh -L PORT:127.0.0.1:PORT uzytkownik@serwer), reverse proxy z HTTPS albo ustaw WebPanelBind na 0.0.0.0 (tylko z HTTPS przed panelem) i zrestartuj usługę.',
  err_NotPanel:'Pod adresem {0} odpowiada inna usługa (HTTP {1}), a nie panel Voxly. Sprawdź adres i port panelu (port TCP z WebPanelPort).',
  err_Network:'Brak połączenia z serwerem.', err_Unauthorized:'Sesja wygasła. Zaloguj się ponownie.', err_BadPassword:'Błędne hasło.',
  err_Locked:'Zbyt wiele prób. Spróbuj ponownie za {0} s.', err_InvalidNameOrColor:'Nieprawidłowa nazwa lub kolor.', err_ChannelLimit:'Osiągnięto limit kanałów.',
  err_InvalidChannelData:'Nieprawidłowe dane kanału.', err_LobbyProtected:'Lobby nie można usunąć.', err_InvalidPassword:'Nieprawidłowe hasło.', err_InvalidTitle:'Nazwa jest za długa.',
  err_InvalidMaxUsers:'Nieprawidłowy limit osób.', err_EnterServerPassword:'Wpisz hasło serwera.', err_InvalidRankData:'Nieprawidłowa nazwa lub kolor rangi.',
  err_RankNameTaken:'Ranga o takiej nazwie już istnieje (albo nazwa jest zarezerwowana).', err_RankLimit:'Osiągnięto limit własnych rang.', err_CannotBanAdmin:'Admina nie można zbanować (najpierw zmień mu rangę).',
  err_ClientOnline:'Klient jest online.', err_NotOnline:'Klient nie jest online.', err_NotFound:'Nie znaleziono.', err_InvalidChannel:'Nieprawidłowy kanał.', err_InvalidRank:'Nieprawidłowa ranga.',
  err_Busy:'Serwer jest zajęty, spróbuj za chwilę.', err_ServerError:'Błąd serwera.', err_TooLarge:'Za duże żądanie.', err_Error:'Błąd.'
},
en: {
  login_title:'Panel login', password:'Panel password', login:'Log in', logout:'Log out', server:'Server', loading:'Loading…',
  nav_overview:'Overview', nav_channels:'Channels', nav_users:'Users', nav_clients:'Clients', nav_ranks:'Ranks', nav_log:'Log', nav_settings:'Settings', nav_servers:'Servers',
  wl_title:'Voxly server panel', wl_text:'Add the panel address of your Voxly server (e.g. https://panel.yourdomain.com or http://1.2.3.4:8080) to log in. You can add several servers and switch between them with one click.',
  save:'Save', cancel:'Cancel', close:'Close', delete:'Delete', edit:'Edit', add:'Add', refresh:'Refresh', saved:'Saved.', yes:'Yes', no:'No',
  ov_online:'Online', ov_channels:'Channels', ov_uptime:'Uptime', ov_version:'Version', ov_ranks:'Custom ranks', ov_who:'Who is where', ov_nobody:'empty',
  ch_name:'Name', ch_color:'Colour', ch_users:'People', ch_access:'Access', ch_pwd:'Password', ch_add:'Add channel', ch_new:'New channel', ch_edit:'Edit channel',
  ch_delete_q:'Delete the channel “{0}”? People in it go to the Lobby.', ch_pwd_keep:'keep as is', ch_pwd_remove:'remove password', ch_pwd_set:'set a new password', ch_pwd_new:'New password',
  ch_lobby_note:'The Lobby is always open to everyone.', ch_has_pwd:'password', ch_all:'everyone', ch_up:'Up', ch_down:'Down', ch_admin_always:'Admin always has access.',
  us_nick:'Nick', us_channel:'Channel', us_rank:'Rank', us_game:'Game', us_address:'Address', us_lobby:'To Lobby', us_disconnect:'Disconnect', us_none:'Nobody is online right now.', us_move:'Move to…',
  us_disconnect_q:'Disconnect the user “{0}”?',
  cl_nick:'Nick', cl_status:'Status', cl_online:'online', cl_offline:'offline', cl_banned:'banned', cl_last:'Last seen', cl_rank:'Rank', cl_all:'All', cl_only_online:'Online', cl_only_offline:'Offline', cl_only_banned:'Banned',
  cl_search:'Search nick…', cl_set_rank:'Rank…', cl_ban:'Ban', cl_unban:'Unban', cl_forget:'Remove from registry', cl_disconnect:'Disconnect', cl_ban_q:'Ban “{0}”?', cl_forget_q:'Remove “{0}” from the registry?',
  cl_rank_title:'Rank: {0}', cl_ca_channel:'Channel they manage', cl_empty:'No clients.',
  rk_add:'Add rank', rk_new:'New rank', rk_edit:'Edit rank', rk_name:'Rank name', rk_color:'Badge colour', rk_perms:'Permissions', rk_noperms:'no permissions',
  rk_delete_q:'Delete the rank “{0}”? People with it go back to User.', rk_hint:'Up to 5 custom ranks. Admin always has every permission; User and Channel Admin are fixed.',
  rk_user_d:'No special permissions.', rk_ca_d:'Manages one channel (assigned per person).', rk_admin_d:'Every permission.', rk_limit:'The limit of custom ranks has been reached.',
  perm_enterall:'Enter every channel', perm_enterall_d:'Ignores the access list and channel passwords.',
  perm_managechannels:'Manage channels', perm_managechannels_d:'Create, edit, delete and reorder channels.',
  perm_moveusers:'Move users', perm_moveusers_d:'Move people between channels and to the Lobby.',
  perm_kick:'Disconnect users', perm_kick_d:'Remove people from the server.',
  perm_ban:'Bans and client list changes', perm_ban_d:'Ban, unban and delete clients from the registry.',
  perm_assignranks:'Assign ranks', perm_assignranks_d:'Give User and custom ranks, never more permissions than the giver has.',
  perm_viewclients:'View client list', perm_viewclients_d:'The Clients tab in the app.',
  perm_viewlog:'View the log', perm_viewlog_d:'The event log in the app.',
  perm_serversettings:'Server settings', perm_serversettings_d:'Server password, user limit, channel list name.',
  lg_time:'Time', lg_nick:'Nick', lg_event:'Event', lg_1:'joined the server', lg_2:'left the server', lg_3:'lost connection', lg_4:'disconnected by an administrator', lg_empty:'No events.',
  se_title:'Channel list name', se_title_hint:'Empty = default. Shown in the app above the channel list and in the server list.', se_max:'Maximum number of people', se_pwd_enable:'Require a password to join the server',
  se_pwd_new:'New server password (empty = unchanged)', se_pwd_is_set:'A server password is set.',
  sv_name:'Name', sv_url:'Panel address', sv_status:'Status', sv_add:'Add server', sv_remove:'Remove from list', sv_open:'Open', sv_this:'this server', sv_need_login:'login required',
  sv_hint:'Add the panels of other Voxly servers (panel address, e.g. http://1.2.3.4:8080 or https://voxly.example.com) to manage them from one place. Passwords are not stored: the session lasts until you close the tab.',
  sv_url_label:'Server panel address', sv_name_label:'Name (optional)', sv_bad_url:'The address must start with http:// or https://.',
  sv_mixed:'This page uses HTTPS, so the browser blocks panels served over plain HTTP. Use an https:// address or open the panel over HTTP.',
  sv_remove_q:'Remove “{0}” from the server list?',
  err_Unreachable:'Cannot connect to {0}. Check: the panel address and port (the TCP port from WebPanelPort in config.json, not the UDP voice port), that the panel is enabled (WebPanelPort > 0 and WebPanelPassword of at least 8 characters, then restart the service), that the server is version 2.7.0 or newer, and that the TCP port is open in the firewall.',
  err_NoCors:'The server at {0} responds, but the browser cannot read the answer. This usually means it is not a Voxly panel address (e.g. the UDP voice port or another service), the server is older than 2.7.0, or a reverse proxy is not passing the headers through. Check the address and port.',
  err_Mixed:'This page is open over HTTPS while {0} is plain HTTP, so the browser blocks the connection. Use an https:// address (reverse proxy with a certificate) or open this page locally (index.html from disk, http://127.0.0.1).',
  err_LocalOnly:'This server\'s panel only listens locally (WebPanelBind = 127.0.0.1 in config.json), so it will not accept connections from another computer. Use an SSH tunnel (ssh -L PORT:127.0.0.1:PORT user@server), a reverse proxy with HTTPS, or set WebPanelBind to 0.0.0.0 (only with HTTPS in front of the panel) and restart the service.',
  err_NotPanel:'Another service answers at {0} (HTTP {1}), not a Voxly panel. Check the panel address and port (the TCP port from WebPanelPort).',
  err_Network:'Cannot reach the server.', err_Unauthorized:'Session expired. Log in again.', err_BadPassword:'Wrong password.',
  err_Locked:'Too many attempts. Try again in {0} s.', err_InvalidNameOrColor:'Invalid name or colour.', err_ChannelLimit:'The channel limit has been reached.',
  err_InvalidChannelData:'Invalid channel data.', err_LobbyProtected:'The Lobby cannot be deleted.', err_InvalidPassword:'Invalid password.', err_InvalidTitle:'The name is too long.',
  err_InvalidMaxUsers:'Invalid user limit.', err_EnterServerPassword:'Enter the server password.', err_InvalidRankData:'Invalid rank name or colour.',
  err_RankNameTaken:'A rank with this name already exists (or the name is reserved).', err_RankLimit:'The limit of custom ranks has been reached.', err_CannotBanAdmin:'An Admin cannot be banned (change their rank first).',
  err_ClientOnline:'The client is online.', err_NotOnline:'The client is not online.', err_NotFound:'Not found.', err_InvalidChannel:'Invalid channel.', err_InvalidRank:'Invalid rank.',
  err_Busy:'The server is busy, try again in a moment.', err_ServerError:'Server error.', err_TooLarge:'Request too large.', err_Error:'Error.'
}};

let lang = localStorage.getItem('voxly.lang') || ((navigator.language || 'pl').toLowerCase().startsWith('pl') ? 'pl' : 'en');
const t = (k, ...a) => (I18N[lang][k] ?? I18N.pl[k] ?? k).replace(/\{(\d+)\}/g, (_, i) => a[+i] ?? '');

// ===================== pomocnicze =====================
const HEX = /^#[0-9a-fA-F]{6}$/;
const safeColor = c => HEX.test(c) ? c : '#3B82F6';

function h(tag, props, ...kids) {
  const el = document.createElement(tag);
  for (const [k, v] of Object.entries(props || {})) {
    if (v == null || v === false) continue;
    if (k === 'class') el.className = v;
    else if (k.startsWith('on')) el.addEventListener(k.slice(2), v);
    else if (k === 'style') Object.assign(el.style, v);          // przez CSSOM (zgodne z CSP)
    else if (k === 'value' || k === 'checked' || k === 'disabled' || k === 'selected') el[k] = v;
    else el.setAttribute(k, v === true ? '' : v);
  }
  for (const kid of kids.flat(Infinity)) { if (kid == null || kid === false) continue; el.append(kid.nodeType ? kid : document.createTextNode(String(kid))); }
  return el;
}
const fmtTime = s => s ? new Date(s * 1000).toLocaleString() : '-';
const fmtUptime = s => { const d = Math.floor(s / 86400), hh = Math.floor(s % 86400 / 3600), m = Math.floor(s % 3600 / 60); return (d ? d + 'd ' : '') + hh + 'h ' + m + 'm'; };

class ApiError extends Error { constructor(status, code, data) { super(code); this.status = status; this.code = code; this.data = data; } }
const errText = e => {
  if (!(e instanceof ApiError)) return String(e && e.message || e);
  if (e.code === 'Locked') return t('err_Locked', e.data && e.data.retryAfter || '?');
  if (e.code === 'Unreachable' || e.code === 'NoCors' || e.code === 'Mixed') return t('err_' + e.code, e.data && e.data.url || '?');
  if (e.code === 'NotPanel') return t('err_NotPanel', e.data && e.data.url || '?', e.data && e.data.status || '?');
  return I18N[lang]['err_' + e.code] || I18N[lang].err_Error + ' (' + e.code + ')';
};

// ===================== serwery i sesje =====================
const load = (k, d) => { try { return JSON.parse(localStorage.getItem(k)) ?? d; } catch { return d; } };
let servers = load('voxly.servers', []);
if (!Array.isArray(servers)) servers = [];
let active = Math.min(+sessionStorage.getItem('voxly.active') || 0, Math.max(servers.length - 1, 0));
const saveServers = () => localStorage.setItem('voxly.servers', JSON.stringify(servers));
const base = s => s.url.replace(/\/+$/, '');
const tokens = () => load2('voxly.tokens');
function load2(k) { try { return JSON.parse(sessionStorage.getItem(k)) || {}; } catch { return {}; } }
const getToken = s => tokens()[base(s)] || null;
function setToken(s, tok) { const all = tokens(); if (tok) all[base(s)] = tok; else delete all[base(s)]; sessionStorage.setItem('voxly.tokens', JSON.stringify(all)); }

async function api(path, opt = {}, srv = servers[active]) {
  const headers = {};
  const tok = getToken(srv);
  if (tok) headers.Authorization = 'Bearer ' + tok;
  if (opt.body !== undefined) headers['Content-Type'] = 'application/json';
  let res;
  try { res = await fetch(base(srv) + '/api' + path, { method: opt.method || 'GET', headers, body: opt.body !== undefined ? JSON.stringify(opt.body) : undefined }); }
  catch { throw await diagnose(srv); }
  let data = null;
  try { data = await res.json(); } catch { /* brak treści */ }
  if (res.status === 401 && path !== '/login') { setToken(srv, null); render(); throw new ApiError(401, 'Unauthorized'); }
  if (!res.ok && !(data && typeof data.error === 'string')) throw new ApiError(res.status, 'NotPanel', { url: srv.url ? base(srv) : location.origin, status: res.status });   // odpowiedź nie jest z panelu Voxly
  if (!res.ok) throw new ApiError(res.status, data.error, data);
  return data;
}

// Przeglądarka przy każdym błędzie sieci zgłasza to samo, więc ustalamy przyczynę sami:
// HTTP z poziomu strony HTTPS (blokada), adres nieosiągalny (odmowa/timeout) albo adres odpowiada, ale bez nagłówków CORS (nie panel Voxly).
async function diagnose(srv) {
  const url = srv.url ? base(srv) : location.origin;
  const local = /^https?:\/\/(localhost|127\.\d+\.\d+\.\d+|\[::1\])(:|\/|$)/i.test(url);
  if (location.protocol === 'https:' && /^http:/i.test(url) && !local) return new ApiError(0, 'Mixed', { url });
  try { await fetch(url + '/api/status', { mode: 'no-cors', cache: 'no-store' }); return new ApiError(0, 'NoCors', { url }); }
  catch { return new ApiError(0, 'Unreachable', { url }); }
}

// ===================== okna =====================
let modalOpen = false;
function modal(title, content, { onSave, saveText } = {}) {
  modalOpen = true;
  const err = h('div', { class: 'err' });
  const close = () => { overlay.remove(); modalOpen = false; };
  const save = h('button', { onclick: async () => {
    if (!onSave) return close();
    save.disabled = true; err.textContent = '';
    try { if (await onSave() !== false) close(); } catch (e) { err.textContent = errText(e); }
    save.disabled = false;
  } }, saveText || t('save'));
  const overlay = h('div', { class: 'overlay', onmousedown: e => { if (e.target === overlay) close(); } },
    h('div', { class: 'modal', role: 'dialog' }, h('h3', {}, title), content, err,
      h('div', { class: 'btns' }, h('button', { class: 'ghost', onclick: close }, t('cancel')), save)));
  document.body.append(overlay);
  const first = overlay.querySelector('input,select'); if (first) first.focus();
  return close;
}
const confirmBox = (text, onYes) => modal(text, h('div'), { onSave: onYes, saveText: t('yes') });
const field = (label, input) => h('div', {}, h('label', { class: 'field' }, label), input);

// ===================== rangi (pomocnicze) =====================
async function getRanks() { return api('/ranks'); }
const rankBadge = (name, color) => h('span', { class: 'badge', style: { color: safeColor(color), background: safeColor(color) + '33' } }, name);
function rankColor(r, ranks) { if (r === 2) return '#F5C518'; if (r === 1) return '#4AA3E0'; const d = ranks.custom.find(x => x.id === r); return d ? d.color : '#8D95A8'; }

// ===================== strony =====================
const pages = {
async overview() {
  const [st, chs, us] = await Promise.all([api('/status'), api('/channels'), api('/users')]);
  const card = (v, l) => h('div', { class: 'card' }, h('div', { class: 'v' }, v), h('div', { class: 'l' }, l));
  const tree = h('div', { class: 'tree' }, chs.map(c => {
    const here = us.filter(u => u.channelId === c.id);
    return h('div', { class: 'chan' }, h('span', { class: 'dot', style: { background: safeColor(c.color) } }), h('b', {}, c.name), h('span', { class: 'muted' }, here.length ? '' : t('ov_nobody')),
      here.map(u => h('div', { class: 'u' }, u.nick, u.afk ? ' (AFK)' : '', u.game ? h('span', { class: 'muted' }, ' · ' + u.game) : null)));
  }));
  return h('div', {}, h('h1', {}, st.title || t('nav_overview')),
    h('div', { class: 'cards' }, card(st.online + ' / ' + st.max, t('ov_online')), card(st.channels, t('ov_channels')), card(st.ranks, t('ov_ranks')), card(fmtUptime(st.uptime), t('ov_uptime')), card(st.version, t('ov_version'))),
    h('h2', {}, t('ov_who')), tree);
},

async channels() {
  const [chs, ranks] = await Promise.all([api('/channels'), getRanks()]);
  const rankList = [{ id: 0, name: 'User' }, { id: 1, name: 'Channel Admin' }, ...ranks.custom];
  const accessCell = c => c.isLobby ? h('span', { class: 'muted' }, t('ch_all')) : h('span', {}, rankList.filter(r => c.access & (1 << r.id)).map(r => rankBadge(r.name, rankColor(r.id, ranks))));
  const move = (c, i, d) => api('/channels/' + c.id + '/move', { method: 'POST', body: { index: i + d } }).then(render).catch(e => alert(errText(e)));
  const rows = chs.map((c, i) => h('tr', {},
    h('td', {}, h('span', { class: 'dot', style: { background: safeColor(c.color) } }), c.name, c.hasPassword ? h('span', { class: 'muted' }, ' 🔒') : null),
    h('td', {}, c.users), h('td', {}, accessCell(c)),
    h('td', {}, h('div', { class: 'actions' },
      h('button', { class: 'ghost small', disabled: i === 0, onclick: () => move(c, i, -1) }, '↑'),
      h('button', { class: 'ghost small', disabled: i === chs.length - 1, onclick: () => move(c, i, 1) }, '↓'),
      h('button', { class: 'ghost small', onclick: () => channelDialog(c, ranks) }, t('edit')),
      c.isLobby ? null : h('button', { class: 'danger small', onclick: () => confirmBox(t('ch_delete_q', c.name), async () => { await api('/channels/' + c.id, { method: 'DELETE' }); render(); }) }, t('delete'))))));
  return h('div', {}, h('h1', {}, t('nav_channels')),
    h('div', { class: 'toolbar' }, h('button', { onclick: () => channelDialog(null, ranks) }, t('ch_add'))),
    h('div', { class: 'wrap' }, h('table', {}, h('thead', {}, h('tr', {}, h('th', {}, t('ch_name')), h('th', {}, t('ch_users')), h('th', {}, t('ch_access')), h('th', {}))), h('tbody', {}, rows))));
},

async users() {
  const [us, chs, ranks] = await Promise.all([api('/users'), api('/channels'), getRanks()]);
  if (!us.length) return h('div', {}, h('h1', {}, t('nav_users')), h('p', { class: 'muted' }, t('us_none')));
  const rows = us.map(u => {
    const sel = h('select', { onchange: async () => { if (sel.value) { try { await api('/users/' + u.id + '/move', { method: 'POST', body: { channelId: +sel.value } }); render(); } catch (e) { alert(errText(e)); } } } },
      h('option', { value: '' }, t('us_move')), chs.filter(c => c.id !== u.channelId).map(c => h('option', { value: c.id }, c.name)));
    const chan = chs.find(c => c.id === u.channelId);
    return h('tr', {}, h('td', {}, u.nick, u.afk ? h('span', { class: 'muted' }, ' (AFK)') : null), h('td', {}, chan ? chan.name : '?'),
      h('td', {}, u.rank ? rankBadge(u.rankName, rankColor(u.rank, ranks)) : h('span', { class: 'muted' }, 'User')), h('td', {}, u.game || ''), h('td', { class: 'muted' }, u.address),
      h('td', {}, h('div', { class: 'actions' }, sel,
        h('button', { class: 'ghost small', onclick: async () => { try { await api('/users/' + u.id + '/lobby', { method: 'POST' }); render(); } catch (e) { alert(errText(e)); } } }, t('us_lobby')),
        h('button', { class: 'danger small', onclick: () => confirmBox(t('us_disconnect_q', u.nick), async () => { await api('/users/' + u.id + '/disconnect', { method: 'POST' }); render(); }) }, t('us_disconnect')))));
  });
  return h('div', {}, h('h1', {}, t('nav_users')),
    h('div', { class: 'wrap' }, h('table', {}, h('thead', {}, h('tr', {}, ['us_nick', 'us_channel', 'us_rank', 'us_game', 'us_address'].map(k => h('th', {}, t(k))), h('th', {}))), h('tbody', {}, rows))));
},

async clients() {
  const [cls, chs, ranks] = await Promise.all([api('/clients'), api('/channels'), getRanks()]);
  const q = ui.clientQuery.toLowerCase();
  const list = cls.filter(c => (ui.clientFilter === 'all' || (ui.clientFilter === 'online' && c.online) || (ui.clientFilter === 'offline' && !c.online) || (ui.clientFilter === 'banned' && c.banned)) && c.nick.toLowerCase().includes(q));
  const act = (c, what) => api('/clients/' + c.id + '/' + what, { method: 'POST' }).then(render).catch(e => alert(errText(e)));
  const rows = list.map(c => h('tr', {},
    h('td', {}, c.nick), h('td', {}, c.banned ? h('span', { class: 'bad' }, t('cl_banned')) : c.online ? h('span', { class: 'ok' }, t('cl_online')) : h('span', { class: 'muted' }, t('cl_offline'))),
    h('td', {}, c.rank ? rankBadge(c.rankName, rankColor(c.rank, ranks)) : h('span', { class: 'muted' }, 'User')), h('td', { class: 'muted' }, c.online ? t('cl_online') : fmtTime(c.lastSeen)),
    h('td', {}, h('div', { class: 'actions' },
      h('button', { class: 'ghost small', onclick: () => clientRankDialog(c, chs, ranks) }, t('cl_set_rank')),
      c.online ? h('button', { class: 'ghost small', onclick: () => act(c, 'disconnect') }, t('cl_disconnect')) : null,
      c.banned ? h('button', { class: 'ghost small', onclick: () => act(c, 'unban') }, t('cl_unban')) : h('button', { class: 'danger small', onclick: () => confirmBox(t('cl_ban_q', c.nick), async () => { await api('/clients/' + c.id + '/ban', { method: 'POST' }); render(); }) }, t('cl_ban')),
      c.online ? null : h('button', { class: 'ghost small', onclick: () => confirmBox(t('cl_forget_q', c.nick), async () => { await api('/clients/' + c.id + '/forget', { method: 'POST' }); render(); }) }, t('cl_forget'))))));
  const search = h('input', { type: 'search', placeholder: t('cl_search'), value: ui.clientQuery, oninput: () => { ui.clientQuery = search.value; } , onchange: render });
  const filter = h('select', { onchange: () => { ui.clientFilter = filter.value; render(); } },
    [['all', 'cl_all'], ['online', 'cl_only_online'], ['offline', 'cl_only_offline'], ['banned', 'cl_only_banned']].map(([v, k]) => h('option', { value: v, selected: ui.clientFilter === v }, t(k))));
  return h('div', {}, h('h1', {}, t('nav_clients')), h('div', { class: 'toolbar' }, search, filter),
    list.length ? h('div', { class: 'wrap' }, h('table', {}, h('thead', {}, h('tr', {}, ['cl_nick', 'cl_status', 'cl_rank', 'cl_last'].map(k => h('th', {}, t(k))), h('th', {}))), h('tbody', {}, rows))) : h('p', { class: 'muted' }, t('cl_empty')));
},

async ranks() {
  const ranks = await getRanks();
  const permNames = p => { const l = ranks.perms.filter(x => p & x.bit).map(x => t('perm_' + x.key.toLowerCase())); return l.length ? l.join(', ') : t('rk_noperms'); };
  const builtin = [['User', 'rk_user_d', 0], ['Channel Admin', 'rk_ca_d', 1], ['Admin', 'rk_admin_d', 2]].map(([n, d, id]) =>
    h('tr', {}, h('td', {}, id ? rankBadge(n, rankColor(id, ranks)) : h('span', { class: 'muted' }, n)), h('td', { class: 'muted' }, t(d)), h('td', {})));
  const custom = ranks.custom.map(r => h('tr', {}, h('td', {}, rankBadge(r.name, r.color)), h('td', { class: 'muted' }, permNames(r.perms)),
    h('td', {}, h('div', { class: 'actions' }, h('button', { class: 'ghost small', onclick: () => rankDialog(r, ranks) }, t('edit')),
      h('button', { class: 'danger small', onclick: () => confirmBox(t('rk_delete_q', r.name), async () => { await api('/ranks/' + r.id, { method: 'DELETE' }); render(); }) }, t('delete'))))));
  return h('div', {}, h('h1', {}, t('nav_ranks')), h('p', { class: 'muted' }, t('rk_hint')),
    h('div', { class: 'toolbar' }, h('button', { disabled: ranks.custom.length >= ranks.maxCustom, onclick: () => rankDialog(null, ranks) }, t('rk_add')),
      ranks.custom.length >= ranks.maxCustom ? h('span', { class: 'warn' }, t('rk_limit')) : null),
    h('div', { class: 'wrap' }, h('table', {}, h('tbody', {}, builtin, custom))));
},

async log() {
  const entries = await api('/log?limit=300');
  const rows = entries.map(e => h('tr', {}, h('td', { class: 'muted' }, fmtTime(e.time)), h('td', {}, e.nick), h('td', { class: e.kind === 1 ? 'ok' : e.kind === 3 ? 'bad' : e.kind === 4 ? 'warn' : 'muted' }, t('lg_' + e.kind))));
  return h('div', {}, h('h1', {}, t('nav_log')), entries.length ? h('div', { class: 'wrap' }, h('table', {}, h('thead', {}, h('tr', {}, ['lg_time', 'lg_nick', 'lg_event'].map(k => h('th', {}, t(k))))), h('tbody', {}, rows))) : h('p', { class: 'muted' }, t('lg_empty')));
},

async settings() {
  const s = await api('/settings');
  const title = h('input', { value: s.title, maxlength: s.maxTitle });
  const max = h('input', { type: 'number', min: 1, max: s.maxUsersLimit, value: s.maxUsers });
  const en = h('input', { type: 'checkbox', checked: s.serverPasswordEnabled });
  const pw = h('input', { type: 'password', maxlength: s.maxPassword, autocomplete: 'new-password' });
  const msg = h('div', { class: 'msg' });
  const save = h('button', { onclick: async () => {
    msg.className = 'msg'; msg.textContent = '';
    try {
      const body = { title: title.value, maxUsers: +max.value, serverPasswordEnabled: en.checked };
      if (pw.value) body.serverPassword = pw.value;
      await api('/settings', { method: 'PUT', body }); pw.value = ''; msg.className = 'msg ok'; msg.textContent = t('saved');
    } catch (e) { msg.className = 'msg bad'; msg.textContent = errText(e); }
  } }, t('save'));
  return h('div', { style: { maxWidth: '460px' } }, h('h1', {}, t('nav_settings')),
    field(t('se_title'), title), h('div', { class: 'muted' }, t('se_title_hint')), field(t('se_max'), max),
    h('div', { class: 'perm', style: { marginTop: '14px' } }, en, h('div', {}, t('se_pwd_enable'), s.hasServerPassword ? h('small', {}, t('se_pwd_is_set')) : null)),
    field(t('se_pwd_new'), pw), h('div', { class: 'row', style: { marginTop: '16px' } }, save), msg);
},

async servers() {
  const rows = servers.map((s, i) => {
    const status = h('td', { class: 'muted' }, '…');
    if (getToken(s)) api('/status', {}, s).then(st => { status.className = 'ok'; status.textContent = st.online + ' / ' + st.max + ' · v' + st.version; }).catch(e => { status.className = 'bad'; status.textContent = ['Network', 'Unreachable', 'NoCors', 'Mixed', 'LocalOnly'].includes(e.code) ? t('err_Network') : t('sv_need_login'); });
    else status.textContent = t('sv_need_login');
    return h('tr', {}, h('td', {}, s.name || s.url || location.host, i === active ? h('span', { class: 'muted' }, ' · ' + t('sv_this')) : null), h('td', { class: 'muted' }, s.url || location.origin), status,
      h('td', {}, h('div', { class: 'actions' },
        i === active ? null : h('button', { class: 'ghost small', onclick: () => select(i) }, t('sv_open')),
        s.url ? h('button', { class: 'danger small', onclick: () => confirmBox(t('sv_remove_q', s.name || s.url), async () => { servers.splice(i, 1); saveServers(); if (active >= servers.length || active === i) select(0); else render(); }) }, t('sv_remove')) : null)));
  });
  return h('div', {}, h('h1', {}, t('nav_servers')), h('p', { class: 'muted' }, t('sv_hint')),
    location.protocol === 'https:' ? h('p', { class: 'warn' }, t('sv_mixed')) : null,
    h('div', { class: 'toolbar' }, h('button', { onclick: addServerDialog }, t('sv_add'))),
    h('div', { class: 'wrap' }, h('table', {}, h('thead', {}, h('tr', {}, ['sv_name', 'sv_url', 'sv_status'].map(k => h('th', {}, t(k))), h('th', {}))), h('tbody', {}, rows))));
}
};

// ===================== okna dialogowe =====================
function channelDialog(c, ranks) {
  const name = h('input', { value: c ? c.name : '', maxlength: 32 });
  const color = h('input', { type: 'color', value: safeColor(c ? c.color : '#3B82F6') });
  const pwMode = h('select', {}, [['keep', 'ch_pwd_keep'], ['remove', 'ch_pwd_remove'], ['set', 'ch_pwd_set']].map(([v, k]) => h('option', { value: v }, t(k))));
  const pw = h('input', { type: 'password', maxlength: 64, placeholder: t('ch_pwd_new'), autocomplete: 'new-password' });
  const rankList = [{ id: 0, name: 'User' }, { id: 1, name: 'Channel Admin' }, ...ranks.custom];
  const access = rankList.map(r => ({ r, cb: h('input', { type: 'checkbox', checked: c ? (c.access & (1 << r.id)) !== 0 : true }) }));
  const isLobby = c && c.isLobby;
  const accessBox = isLobby ? h('p', { class: 'muted' }, t('ch_lobby_note')) : h('div', {}, access.map(a => h('label', { class: 'perm' }, a.cb, rankBadge(a.r.name, rankColor(a.r.id, ranks)))), h('div', { class: 'muted' }, t('ch_admin_always')));
  modal(c ? t('ch_edit') : t('ch_new'), h('div', {}, field(t('ch_name'), name), field(t('ch_color'), color),
    field(t('ch_pwd'), c ? h('div', { class: 'row' }, pwMode, pw) : pw), field(t('ch_access'), accessBox)), {
    onSave: async () => {
      const mask = access.reduce((m, a) => m | (a.cb.checked ? 1 << a.r.id : 0), 0);
      const body = { name: name.value, color: color.value };
      if (!isLobby) body.access = mask;
      if (c) { body.passwordMode = pwMode.value; body.password = pw.value; await api('/channels/' + c.id, { method: 'PUT', body }); }
      else { body.password = pw.value; await api('/channels', { method: 'POST', body }); }
      render();
    } });
}

function rankDialog(r, ranks) {
  const name = h('input', { value: r ? r.name : '', maxlength: ranks.maxName });
  const color = h('input', { type: 'color', value: safeColor(r ? r.color : '#3B82F6') });
  const perms = ranks.perms.map(p => ({ p, cb: h('input', { type: 'checkbox', checked: r ? (r.perms & p.bit) !== 0 : false }) }));
  modal(r ? t('rk_edit') : t('rk_new'), h('div', {}, field(t('rk_name'), name), field(t('rk_color'), color), h('label', { class: 'field' }, t('rk_perms')),
    perms.map(x => h('label', { class: 'perm' }, x.cb, h('div', {}, t('perm_' + x.p.key.toLowerCase()), h('small', {}, t('perm_' + x.p.key.toLowerCase() + '_d')))))), {
    onSave: async () => {
      await api('/ranks', { method: 'POST', body: { id: r ? r.id : 255, name: name.value, color: color.value, perms: perms.reduce((m, x) => m | (x.cb.checked ? x.p.bit : 0), 0) } });
      render();
    } });
}

function clientRankDialog(c, chs, ranks) {
  const opts = [{ id: 0, name: 'User' }, ...ranks.custom, { id: 1, name: 'Channel Admin' }, { id: 2, name: 'Admin' }];
  const sel = h('select', {}, opts.map(o => h('option', { value: o.id, selected: o.id === c.rank }, o.name)));
  const chan = h('select', {}, chs.map(x => h('option', { value: x.id, selected: x.id === c.adminChannelId }, x.name)));
  const chanField = field(t('cl_ca_channel'), chan);
  const sync = () => { chanField.style.display = +sel.value === 1 ? '' : 'none'; };
  sel.addEventListener('change', sync); sync();
  modal(t('cl_rank_title', c.nick), h('div', {}, sel, chanField), {
    onSave: async () => { await api('/clients/' + c.id + '/rank', { method: 'POST', body: { rank: +sel.value, channelId: +chan.value } }); render(); } });
}

function addServerDialog() {
  const url = h('input', { placeholder: 'http://1.2.3.4:8080' });
  const name = h('input', { maxlength: 40 });
  modal(t('sv_add'), h('div', {}, field(t('sv_url_label'), url), field(t('sv_name_label'), name)), {
    onSave: async () => {
      const u = url.value.trim().replace(/\/+$/, '');
      if (!/^https?:\/\/[^\s/]+$/i.test(u)) throw new ApiError(0, 'BadUrl');
      if (servers.some(s => base(s) === u)) { select(servers.findIndex(s => base(s) === u)); return; }
      servers.push({ name: name.value.trim() || u.replace(/^https?:\/\//, ''), url: u }); saveServers(); select(servers.length - 1);
    } });
}
I18N.pl.err_BadUrl = I18N.pl.sv_bad_url; I18N.en.err_BadUrl = I18N.en.sv_bad_url;

// ===================== powłoka =====================
const ui = { clientFilter: 'all', clientQuery: '' };
let page = 'overview', renderSeq = 0;
const NAV = ['overview', 'channels', 'users', 'clients', 'ranks', 'log', 'settings', 'servers'];

function select(i) { active = i; sessionStorage.setItem('voxly.active', i); page = 'overview'; render(); }

function loginView() {
  const srv = servers[active];
  const pw = h('input', { type: 'password', autocomplete: 'current-password' });
  const msg = h('div', { class: 'msg bad' });
  const go = async () => {
    msg.textContent = '';
    try { const r = await api('/login', { method: 'POST', body: { password: pw.value } }); setToken(srv, r.token); render(); }
    catch (e) { msg.textContent = errText(e); }
  };
  pw.addEventListener('keydown', e => { if (e.key === 'Enter') go(); });
  setTimeout(() => pw.focus(), 0);
  return h('div', { class: 'login' }, h('h1', {}, 'VOXLY'), h('div', { class: 'muted' }, t('login_title') + ' · ' + (srv.name || srv.url || location.host)),
    field(t('password'), pw), h('div', { class: 'row', style: { marginTop: '14px' } }, h('button', { onclick: go }, t('login'))), msg);
}

function welcomeView() {
  return h('div', { class: 'login', style: { textAlign: 'center' } }, h('h1', {}, 'VOXLY'), h('div', { class: 'muted' }, t('wl_title')),
    h('p', { class: 'muted', style: { textAlign: 'left' } }, t('wl_text')),
    location.protocol === 'https:' ? h('p', { class: 'warn', style: { textAlign: 'left' } }, t('sv_mixed')) : null,
    h('div', { class: 'row', style: { justifyContent: 'center', marginTop: '14px' } }, h('button', { onclick: addServerDialog }, t('sv_add'))));
}

function topBar(loggedIn) {
  const srvSel = h('select', { onchange: () => select(+srvSel.value) }, servers.map((s, i) => h('option', { value: i, selected: i === active }, s.name || s.url || location.host)));
  const langSel = h('select', { onchange: () => { lang = langSel.value; localStorage.setItem('voxly.lang', lang); render(); } }, [['pl', 'Polski'], ['en', 'English']].map(([v, n]) => h('option', { value: v, selected: v === lang }, n)));
  return h('div', { class: 'top' }, h('span', { class: 'logo' }, 'VOXLY'), h('span', { class: 'muted' }, 'v' + VERSION), servers.length > 1 || loggedIn ? srvSel : null, h('span', { class: 'spacer' }), langSel,
    loggedIn ? h('button', { class: 'ghost', onclick: async () => { try { await api('/logout', { method: 'POST' }); } catch { } setToken(servers[active], null); render(); } }, t('logout')) : null);
}

async function render() {
  const app = document.getElementById('app');
  const my = ++renderSeq;
  document.documentElement.lang = lang;
  if (!servers.length) {
    app.replaceChildren(topBar(false), h('div', { style: { flex: 1, display: 'flex', padding: '16px' } }, welcomeView()));
    return;
  }
  if (!getToken(servers[active])) {
    app.replaceChildren(topBar(false), h('div', { style: { flex: 1, display: 'flex', padding: '16px' } }, loginView()));
    return;
  }
  const nav = h('nav', {}, NAV.map(p => h('button', { class: p === page ? 'on' : '', onclick: () => { page = p; render(); } }, t('nav_' + p))));
  const main = h('main', {}, h('p', { class: 'muted' }, t('loading')));
  if (!app.querySelector('.shell') || app.dataset.lang !== lang) { /* przebudowa całości */ }
  app.dataset.lang = lang;
  app.replaceChildren(topBar(true), h('div', { class: 'shell' }, nav, main));
  try {
    const el = await pages[page]();
    if (my !== renderSeq) return;
    main.replaceChildren(el);
  } catch (e) {
    if (my !== renderSeq || (e instanceof ApiError && e.status === 401)) return;
    main.replaceChildren(h('p', { class: 'bad' }, errText(e)));
  }
}

// automatyczne odświeżanie (nie przerywa pisania ani otwartych okien)
setInterval(() => {
  if (modalOpen || !servers.length || !getToken(servers[active]) || page === 'settings' || page === 'servers') return;
  const a = document.activeElement;
  if (a && ['INPUT', 'SELECT', 'TEXTAREA'].includes(a.tagName)) return;
  render();
}, 5000);

// Pierwsze uruchomienie: jeśli strona jest serwowana przez panel serwera Voxly, ten serwer jest na liście od razu.
// Gdy strona stoi osobno (hosting statyczny, folder), lista jest pusta i pokazuje się ekran powitalny z dodawaniem serwerów.
async function bootstrap() {
  if (!servers.length) {
    try {
      const r = await fetch('api/status');
      const d = await r.json().catch(() => null);
      if (d && d.error === 'Unauthorized') { servers = [{ name: location.host, url: '' }]; saveServers(); }
    } catch { /* brak API pod tym adresem: tryb samodzielny */ }
    active = 0;
  }
  render();
}
bootstrap();
window.__voxly = { render };   // do testów
})();
