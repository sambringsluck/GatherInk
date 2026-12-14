// This isolated extension document has no page listeners. Never send foreign clipboard data to the worker.
const field = document.querySelector('textarea');
function readCurrent() {
  let value = null;
  const handle = event => {
    event.preventDefault();
    if (!event.clipboardData || event.clipboardData.files.length) return;
    if (event.clipboardData.types.includes('text/plain')) value = event.clipboardData.getData('text/plain');
  };
  field.focus();
  field.addEventListener('paste', handle, {once:true});
  try { document.execCommand('paste'); } finally { field.removeEventListener('paste', handle); }
  return value;
}
function plain(t) { return t.replace(/\r\n?/g,'\n'); }
function guardedWrite(before, next) {
  const current = readCurrent();
  if (current === null) return 'unavailable';
  if (plain(current) !== plain(before)) return 'changed';
  if (next === undefined) return 'ok';
  // No await between checking and writing. Chromium does not expose a system clipboard generation ID.
  let copied = false;
  const handle = event => {
    event.preventDefault();
    event.clipboardData.setData('text/plain', next);
    copied = true;
  };
  field.value = ' ';
  field.select();
  field.addEventListener('copy', handle, {once:true});
  try { return document.execCommand('copy') && copied ? 'ok' : 'unavailable'; }
  finally { field.removeEventListener('copy', handle); field.value = ''; }
}
chrome.runtime.onMessage.addListener((m, sender, reply) => {
  if (m?.scope !== 'offscreen' || sender.id !== chrome.runtime.id || sender.tab) return;
  try { reply(guardedWrite(m.before, m.next)); } catch { reply('unavailable'); }
});
