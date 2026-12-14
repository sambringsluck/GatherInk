const key=location.hash.slice(1);
const input=document.querySelector('textarea'),panel=document.querySelector('div');
const back=document.getElementById('back'),action=document.getElementById('action');
const tell=(op,data={})=>chrome.runtime.sendMessage({scope:'gather',op,key,...data}).catch(()=>null);
let busy=false,old='';
function resize(){
  input.style.height='26px';
  const height=Math.min(144,input.hidden?panel.scrollHeight+2:Math.max(26,input.scrollHeight));
  input.style.height=height+'px';tell('resize',{height});
}
function open(){
  panel.hidden=true;input.hidden=false;resize();
  input.focus({preventScroll:true});input.setSelectionRange(input.value.length,input.value.length);
}
function dialog(text,clear) {
  panel.querySelector('p').textContent=text;
  input.hidden=true;panel.hidden=false;
  action.textContent=clear?'清空暂存':'放弃修改';
  action.onclick=()=>clear?save(true):tell('cancel');
  back.onclick=()=>{if(clear)input.value=old;open()};
  resize();back.focus();
}
async function save(confirm=false) {
  if(busy || !input.isConnected)return;
  if(!input.value&&!confirm){dialog('清空暂存和撤销记录？系统剪贴板保留原文。',true);return;}
  if(input.value===old){tell('cancel');return;}
  busy=true;input.readOnly=true;
  const reply=await tell('edit',{text:input.value});
  busy=false;input.readOnly=false;
  if(!reply?.ok) dialog(reply?.error||'未能保存，请手动复制修改稿。',false);
}
input.oninput=resize;
input.onkeydown=e=>{
  if(e.isComposing||e.keyCode===229)return;
  if(e.key==='Escape'){e.preventDefault();tell('cancel')}
  if(e.key==='Enter'&&!e.shiftKey){e.preventDefault();save()}
};
input.onblur=()=>{if(!input.hidden&&!busy)save()};
if(key&&window!==parent)tell('init').then(reply=>{
  if(typeof reply?.text==='string'){old=input.value=reply.text;open()}
});
