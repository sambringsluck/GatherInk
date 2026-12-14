const DEFAULTS = {first:true, dismiss:'move', where:'up', mixed:true, mode:'smart', mask:false, paused:false, exclude:''};
async function preferences() {
  const {prefs} = await chrome.storage.local.get('prefs');
  return {...DEFAULTS,...prefs};
}
function exempt(url,prefs) {
  let host;
  try { host = new URL(url).hostname.toLowerCase() } catch { return true; }
  return prefs.paused || prefs.exclude.toLowerCase().split(/[ ,，\n]+/).some(s => s && (host===s || host.endsWith('.'+s)));
}
