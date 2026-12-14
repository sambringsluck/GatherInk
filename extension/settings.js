const $=id=>document.getElementById(id);
function sample(){
  $('demo').textContent=($('mask').checked?'已复制':'GatherInk 拾文')+'　 ×';
  $('demo').parentElement.classList.toggle('below',$('where').value==='down');
  $('mixed').disabled=$('mode').value!=='smart';
  $('example').textContent=joinText('研究','AI models',$('mode').value,$('mixed').checked);
}
document.querySelectorAll('nav button').forEach(b=>b.onclick=()=>{
  document.querySelectorAll('nav button').forEach(z=>{
    z.setAttribute('aria-pressed',String(z===b));$(z.dataset.id).hidden=z!==b;
  });
});
const shortcutsURL=(navigator.userAgent.includes('Edg/')?'edge':'chrome')+'://extensions/shortcuts';
let bindingRequest=0;
async function bindings(){
 const request=++bindingRequest;
 try{
  const {os}=await chrome.runtime.getPlatformInfo();
  $('copy').textContent=os==='mac'?'⌘ C':'Ctrl+C';$('paste').textContent=os==='mac'?'⌘ V':'Ctrl+V';
  const commands=await chrome.commands.getAll();
  if(request!==bindingRequest)return;
  for(const key of ['append','review','undo']) {
    $(key).textContent=commands.find(c=>c.name===key)?.shortcut||'未绑定';
  }
  $('keyState').textContent=$('append').textContent==='未绑定'?'追加快捷键未绑定。可在浏览器里改键，也可用右键菜单。':'在浏览器的 GatherInk 拾文条目中选择“追加选中文字”，按下新组合。返回此处即可查看结果。';
 }catch{
  if(request!==bindingRequest)return;
  for(const key of ['append','review','undo'])$(key).textContent='读取失败';
  $('keyState').textContent='请在浏览器地址栏打开 '+shortcutsURL+' 查看绑定。';
 }
}
async function init(){
  const prefs=await preferences();
  for(const key of Object.keys(DEFAULTS)){
    const el=$(key);const prop=el.type==='checkbox'?'checked':'value';
    el[prop]=prefs[key];
    el.onchange=async()=>{
      if(key==='exclude'){
        const hosts=el.value.toLowerCase().trim().split(/[\n ,，]+/).filter(Boolean);
        try {
          el.value=hosts.map(h=>{
            if(/[\/:?#@*]/.test(h))throw new Error();
            return new URL('https://'+h).hostname;
          }).join('\n');
        }catch{$('status').textContent='请只填写域名，不含路径或协议';el.focus();return;}
      }
      prefs[key]=el[prop];sample();
      try{await chrome.storage.local.set({prefs});$('status').textContent='已保存到本机';}
      catch{$('status').textContent='保存失败，请重试'}
    };
  }
  sample();bindings();
}
$('change').onclick=async()=>{
  try { await chrome.tabs.create({url:shortcutsURL}); }
  catch { $('keyState').textContent='未能自动打开，请在浏览器地址栏输入 '+shortcutsURL; }
};
$('forget').onclick=async()=>{
  const reply=await chrome.runtime.sendMessage({scope:'gather',op:'forget'});
  $('status').textContent=reply?.ok?'暂存已清空，剪贴板未改变':'未清空，请重试';
};
window.addEventListener('focus',bindings);
document.addEventListener('visibilitychange',()=>{if(!document.hidden)bindings()});
document.querySelector('[data-id="keys"]').addEventListener('click',bindings);
init();
