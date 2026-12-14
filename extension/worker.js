'use strict';
importScripts('shared.js','join.js');
const ttl = 10*60*1000;
const maxText = 32768;
const editUrl = chrome.runtime.getURL('edit.html');
const settingsUrl = chrome.runtime.getURL('settings.html');
const endpoint = chrome.runtime.getURL('offscreen.html');
const store = chrome.storage.session;
let queue = Promise.resolve();
function serialize(f) {
  const task = queue.then(f);
  queue = task.catch(() => {});
  return task;
}
function send(tabId,payload) {
  return chrome.tabs.sendMessage(tabId,payload,{frameId:0}).catch(()=>null);
}
async function clear() {
  const {draft} = await store.get('draft');
  await store.remove('draft');
  await chrome.alarms.clear('expire');
  if (draft) await send(draft.owner,{op:'hide',key:draft.key});
}
async function current() {
  const {draft} = await store.get('draft');
  if (draft && draft.expires <= Date.now()) { await clear(); return null; }
  return draft;
}
async function put(draft,tab,refresh=true) {
  if (draft.owner != null && draft.owner !== tab) await send(draft.owner,{op:'hide',key:draft.key});
  draft.owner=tab; draft.key=crypto.randomUUID();
  if(refresh) draft.expires=Date.now()+ttl;
  await store.set({draft});
  await chrome.alarms.create('expire',{when:draft.expires});
}
async function transact(before,next) {
  const open = await chrome.runtime.getContexts({contextTypes:['OFFSCREEN_DOCUMENT'], documentUrls:[endpoint]});
  if (!open.length) await chrome.offscreen.createDocument({
    url:'offscreen.html',reasons:['CLIPBOARD'],justification:'核对当前复制内容，避免覆盖其他程序的新内容，再写入用户确认的合稿。'
  });
  try { return await chrome.runtime.sendMessage({scope:'offscreen',before,next}); }
  finally { await chrome.offscreen.closeDocument().catch(()=>{}); }
}
function display(d,p,kind) {
  return {key:d.key, dismiss:p.dismiss, where:p.where,
    preview:p.mask?({copy:'已复制',append:'已追加',edit:'已保存',undo:'已撤销'}[kind]||'已暂存'):d.text};
}
async function handle(m,s) {
  const prefs=await preferences();
  if(s.url===settingsUrl) {
    if(m.op==='forget') { await clear(); return {ok:true}; }
    return;
  }
  if(!s.tab || s.tab.incognito) return;
  const tab=s.tab.id;
  const editor=s.url?.split('#')[0]===editUrl && s.frameId!==0;
  if(!editor && (s.frameId!==0 || !/^https?:\/\//.test(s.url) || exempt(s.url,prefs))) return;
  if(prefs.paused) return;
  if(m.op==='copy' && !editor) {
    if(typeof m.text!=='string'||!m.text.trim()||m.text.length>maxText) { await clear(); return; }
    const draft={text:m.text,history:[]};
    const old=await current();
    if(old && old.owner!==tab) await send(old.owner,{op:'hide',key:old.key});
    await put(draft,tab);
    return prefs.first?display(draft,prefs,'copy'):null;
  }
  const d=await current();
  if(!d) return {error:'请先在网页正文中普通复制第一段。'};
  if(editor) {
    if(!m.key || m.key!==d.key || tab!==d.owner) return {error:'暂存稿已变化，本次未保存。'};
    if(m.op==='init') return {text:d.text};
    if(m.op==='resize' || m.op==='cancel') return send(tab,{op:m.op,key:d.key,height:m.height});
    if(m.op!=='edit') return;
    if(m.text==='') { await clear(); return {ok:true}; }
  } else if(!['append','undo','review'].includes(m.op)) return;
  if(m.op==='undo'&&!d.history.length) return {error:'没有可以撤销的操作。'};
  let next;
  if(m.op==='append'||m.op==='edit'){
    if(typeof m.text!=='string'||!m.text.trim()) return {error:'请先选中有效文字。'};
    next=m.op==='edit'?m.text:joinText(d.text,m.text,prefs.mode,prefs.mixed);
    if(next.length>maxText) return {error:'合稿超过 32,768 个字符，未更改剪贴板。'};
  }
  if(m.op==='undo') next=d.history.at(-1);
  if(next===d.text) next=undefined;
  const status=await transact(d.text,next);
  if(status!=='ok'){
    if(status==='changed') return {error:'剪贴板已变化。未覆盖，请普通复制新稿。'};
    return {error:'无法核对剪贴板，未写入。请重新复制。'};
  }
  if(next!==undefined){
    if(m.op==='undo') d.history.pop();
    else { d.history.push(d.text); if(d.history.length>5) d.history.shift(); }
    d.text=next;
  }
  await put(d,tab,m.op!=='review');
  const view=display(d,prefs,m.op);
  if(editor) {
    await send(tab,{op:'saved',key:m.key,view});
    return {ok:true};
  }
  return view;
}
chrome.runtime.onMessage.addListener((m,s,reply)=>{
  if(s.id!==chrome.runtime.id || m?.scope!=='gather') return;
  serialize(()=>handle(m,s)).then(result=>reply(result??null),()=>reply({error:'操作未完成，请检查扩展权限后重试。'}));
  return true;
});
chrome.alarms.onAlarm.addListener(a=>{if(a.name==='expire') serialize(current);});
chrome.storage.onChanged.addListener((changes,area)=>{
  if(area==='local' && changes.prefs) serialize(async()=>{
    const p=changes.prefs.newValue;
    if(p.paused || p.exclude!==changes.prefs.oldValue?.exclude && p.exclude) await clear();
    else if(p.mask) {
      const d=await current();
      if(d) await send(d.owner,{op:'hide',key:d.key});
    }
  });
});
chrome.runtime.onInstalled.addListener(()=>{
  chrome.contextMenus.removeAll(()=>{
    for(const [id,title,contexts] of [['append','追加选中文字',['selection']],['review','查看暂存稿',['page','selection']],['undo','撤销上次追加或编辑',['page','selection']]]) {
      chrome.contextMenus.create({id,title,contexts,documentUrlPatterns:['https://*/*','http://*/*']});
    }
  });
});
function dispatch(op,tab) {
  if(tab?.id!=null && !tab.incognito) send(tab.id,{op:'invoke',action:op});
}
chrome.contextMenus.onClicked.addListener((info,tab)=>{if(!info.frameId && !info.editable) dispatch(info.menuItemId,tab);});
chrome.commands.onCommand.addListener((command,tab)=>dispatch(command,tab));
