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
async function bindings(){
  const {os}=await chrome.runtime.getPlatformInfo();
  $('copy').textContent=os==='mac'?'⌘ C':'Ctrl+C';$('paste').textContent=os==='mac'?'⌘ V':'Ctrl+V';
  for(const c of await chrome.commands.getAll()) if($(c.name))$(c.name).textContent=c.shortcut||'未绑定';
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
  await chrome.tabs.create({url:(navigator.userAgent.includes('Edg/')?'edge':'chrome')+'://extensions/shortcuts'});
};
$('forget').onclick=async()=>{
  const reply=await chrome.runtime.sendMessage({scope:'gather',op:'forget'});
  $('status').textContent=reply?.ok?'暂存已清空，剪贴板未改变':'未清空，请重试';
};
window.addEventListener('focus',bindings);init();
