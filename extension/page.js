(() => {
  'use strict';
  let ui, leave, expiry, hovered=false, serial=0, last=null;
  const api = payload=>chrome.runtime.sendMessage({scope:'gather',...payload}).catch(()=>null);
  const blocked='input,textarea,select,form,[contenteditable],[role="textbox"],[role="searchbox"],[autocomplete],[data-gatherink-ignore]';
  function unsafe(el) { return !!el?.closest?.(blocked) || !!el?.isContentEditable; }
  function selection() {
    const s=getSelection();
    if(!s?.rangeCount || s.isCollapsed || unsafe(document.activeElement) || document.designMode==='on') return null;
    const range=s.getRangeAt(0);
    const parent=n=>n.nodeType===1?n:n.parentElement;
    if(unsafe(parent(s.anchorNode)) || unsafe(parent(s.focusNode))) return null;
    const root=parent(range.commonAncestorContainer);
    if(!root || root.getRootNode()!==document) return null;
    if(range.startContainer!==range.endContainer) {
      for(const el of root.querySelectorAll(blocked)) if(range.intersectsNode(el))return null;
    }
    const value=s.toString();
    if(!value.trim() || value.length>32768) return null;
    return {text:value,range:range.cloneRange()};
  }
  function rect(range) {
    const boxes=range?.getClientRects();
    const box=boxes?.[boxes.length-1];
    if(box && box.width && box.top<innerHeight && box.bottom>0) return box;
    return new DOMRect(innerWidth/2,Math.min(90,innerHeight/2),1,12);
  }
  function stop() { clearTimeout(leave);clearTimeout(expiry);leave=null; }
  function remove() {
    stop();hovered=false;
    const old=ui;ui=null;old?.host.remove();
  }
  function close() { if(!ui?.editing) remove(); }
  function schedule() {
    clearTimeout(expiry);
    if(ui && !ui.editing && !hovered && (ui.alert || ui.dismiss==='time'))
      expiry=setTimeout(close,ui.alert?3500:5000);
  }
  function position() {
    if(!ui)return;
    const r=ui.anchor=rect(ui.range), {host,box}=ui;
    const w=box.offsetWidth,h=box.offsetHeight;
    const left=Math.max(8,Math.min(innerWidth-w-8,r.left+(r.width-w)/2));
    const below=(r.top<h+20||ui.where==='down')&&r.bottom+h+16<innerHeight;
    const top=Math.max(8,Math.min(innerHeight-h-8,below?r.bottom+10:r.top-h-10));
    host.style.setProperty('left',left+'px','important');
    host.style.setProperty('top',top+'px','important');
    box.classList.toggle('below',below);
    box.style.setProperty('--arrow',Math.max(14,Math.min(w-22,r.left+r.width/2-left-4))+'px');
  }
  const css=`
    *{box-sizing:border-box}div{background:#fff;color:#182e30;border:1px solid #ccd8d5;display:flex;align-items:center;position:relative;gap:3px;box-shadow:0 3px 9px #092d2314,0 10px 24px #092d2314;border-radius:10px;padding:6px 6px 6px 12px;max-width:calc(100vw - 16px);width:max-content;min-height:40px}
    div:after{content:"";position:absolute;left:var(--arrow);bottom:-5px;width:8px;height:8px;transform:rotate(45deg);background:white;border:solid #ccd8d5;border-width:0 1px 1px 0}
    .below:after{top:-5px;transform:rotate(225deg)}div.edit{border-color:#379f85;align-items:flex-start;box-shadow:0 0 0 2.5px #16a17e25,0 6px 22px #17342c21}div.edit:after{border-color:#379f85}
    button{background:transparent;border:0;color:inherit;cursor:text;outline-offset:1px;white-space:pre;font:15px/24px -apple-system,BlinkMacSystemFont,'Segoe UI','PingFang SC','Microsoft Yahei',sans-serif;padding:1px 1px 1px 2px;border-radius:4px;min-width:0;min-height:26px;text-align:left;overflow:hidden;flex:1}
    button:hover{background:#f3f8f6}button:focus-visible{outline:2px solid #006d59}
    button.x{width:26px;height:26px;color:#6d7977;cursor:pointer;flex:none;text-align:center;font:20px/22px system-ui}
    iframe{flex:1;min-width:0;width:100%;height:26px;border:0}button.warning{cursor:default;white-space:normal;font-size:13px;line-height:20px}
  `;
  function edit() {
    if(!ui || ui.editing || !ui.key)return;
    stop();ui.editing=true;
    const {box,preview}=ui;
    const frame=document.createElement('iframe');
    frame.title='编辑暂存稿，Enter 保存，Esc 取消';
    frame.referrerPolicy='no-referrer';
    frame.src=chrome.runtime.getURL('edit.html')+'#'+ui.key;
    box.style.width=Math.max(box.offsetWidth,280)+'px';
    box.classList.add('edit');preview.replaceWith(frame);
    ui.frame=frame;position();
  }
  function show(view,range) {
    remove();
    if(!view || document.hidden || !document.documentElement)return;
    const host=document.createElement('div');
    host.style.cssText='all:initial!important;display:block!important;position:fixed!important;z-index:2147483647!important;direction:ltr!important;top:0!important;left:0!important;width:max-content!important;height:auto!important;pointer-events:auto!important;';
    const root=host.attachShadow({mode:'closed'});
    const style=document.createElement('style');
    style.textContent=css;
    const box=document.createElement('div'),preview=document.createElement('button'),x=document.createElement('button');
    preview.type=x.type='button';
    x.textContent='×';x.className='x';x.title='收起并保留内容';x.setAttribute('aria-label',x.title);
    preview.textContent=view.error||view.preview.replace(/[\r\n]+/g,'  ↵  ');
    if(view.error) {preview.className='warning';box.setAttribute('role','alert');}
    else {preview.title='点击编辑，Enter 保存，Esc 取消';preview.setAttribute('aria-label','编辑暂存稿');preview.onclick=e=>{if(e.isTrusted)edit()};}
    box.append(preview,x);root.append(style,box);document.documentElement.append(host);
    box.style.width=Math.min(416,Math.max(184,preview.scrollWidth+58))+'px';preview.scrollLeft=preview.scrollWidth;
    ui={...view,host,box,preview,range,alert:!!view.error};
    x.onpointerdown=e=>{if(!ui?.editing)e.preventDefault()};
    x.onclick=close;
    host.onpointerenter=()=>{hovered=true;stop()};
    host.onpointerleave=()=>{hovered=false;schedule()};
    position();schedule();
  }
  let lastPointer;
  function track(e) {
    const previous=lastPointer;
    lastPointer={x:e.clientX,y:e.clientY};
    if(!ui||ui.editing||ui.alert||ui.dismiss!=='move'||e.pointerType==='touch')return;
    const x=e.clientX,y=e.clientY,r=ui.box.getBoundingClientRect(),a=ui.anchor;
    const inside=z=>x>=z.left-9&&x<=z.right+9&&y>=z.top-9&&y<=z.bottom+9;
    const bridge=x>=Math.min(a.left,r.left)-8&&x<=Math.max(a.right,r.right)+8&&
      y>=Math.min(a.bottom,r.bottom)-6&&y<=Math.max(a.top,r.top)+6;
    if(inside(a)||inside(r)||bridge) {clearTimeout(leave);leave=null;return;}
    const distance=p=>Math.hypot(Math.max(0,r.left-p.x,p.x-r.right),Math.max(0,r.top-p.y,p.y-r.bottom));
    if(previous&&distance(lastPointer)<distance(previous)){clearTimeout(leave);leave=null;}
    if(!leave) leave=setTimeout(close,130);
  }
  window.addEventListener('pointermove',track,true);
  document.addEventListener('pointerleave',()=>{if(ui&&!ui.editing&&ui.dismiss==='move'&&!leave)leave=setTimeout(close,130);});
  window.addEventListener('pointerdown',e=>{if(ui&&e.target!==ui.host)close()},true);
  window.addEventListener('keydown',e=>{if(e.key==='Escape'&&!e.isComposing)close()},true);
  window.addEventListener('resize',position);
  window.addEventListener('scroll',()=>ui?.editing?position():close(),true);
  window.addEventListener('blur',close);
  window.addEventListener('pagehide',()=>{last=null;serial++;remove()});
  document.addEventListener('visibilitychange',()=>{if(document.hidden){serial++;remove()}});
  async function collect(op,event) {
    if(!chrome.runtime?.id||document.hidden||ui?.editing)return;
    const request=++serial, chosen=selection(), range=chosen?.range||last;
    if(op==='copy'&&!chosen){close();return;}
    if(op==='append'&&!chosen) {show({error:'请在网页正文中选中文字，避开输入框。'},range);return;}
    const p=await preferences();
    if(exempt(location.href,p)||request!==serial||event?.defaultPrevented)return;
    if(chosen)last=chosen.range;
    const view=await api({op,text:chosen?.text});
    if(request===serial)show(view,range);
  }
  window.addEventListener('copy',e=>{
    if(!e.isTrusted || !document.hasFocus() || unsafe(e.target) || !navigator.userActivation.isActive)return;
    collect('copy',e).catch(()=>{});
  },true);
  chrome.runtime.onMessage.addListener((m,s,reply)=>{
    if(s.id!==chrome.runtime.id)return;
    if(m.op==='invoke'){collect(m.action).catch(()=>{});reply(true);return;}
    if(ui&&ui.key===m.key){
      if(m.op==='resize'&&ui.frame){ui.frame.style.height=Math.max(26,Math.min(144,m.height))+'px';position();}
      if(m.op==='saved') show(m.view,ui.range);
      if(m.op==='hide'||m.op==='cancel')remove();
    }
    reply(true);
  });
})();
