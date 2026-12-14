// 只在两个原始片段之间插入分隔符。预览和写入共用同一结果。
function joinText(a, b, mode = 'smart', mixed = true) {
  if (!a || !b || mode === 'raw') return a + b;
  const join = gap => a + gap + b;
  const hasSpace = /\s$/u.test(a) || /^\s/u.test(b);
  if (mode === 'space') return join(hasSpace ? '' : ' ');
  if (mode === 'comma') return join(/^\s/u.test(b) ? ',' : ', ');
  if (mode === 'line' || mode === 'blank') {
    const need = mode === 'line' ? 1 : 2;
    const breaks = text => (text.match(/\r\n|[\n\r\u2028\u2029]/g) || []).length;
    const tail = a.match(/[\n\r\u2028\u2029]{0,4}$/u)[0];
    const head = b.match(/^[\n\r\u2028\u2029]{0,4}/u)[0];
    let gap = '';
    while (breaks(tail + gap + head) < need) gap += '\n';
    return join(gap);
  }
  if (hasSpace) return a + b;

  function wholeURL(text) {
    if (!/^https?:\/\/[^\s/\\?#][^\s]*$/iu.test(text)) return false;
    try { return Boolean(new URL(text).hostname); } catch { return false; }
  }
  if (wholeURL(a) && wholeURL(b)) return join('\n');
  // 仅窥看接缝附近，不对整个片段做规范化、剪裁或替换。
  const left = a.slice(-64);
  const right = b.slice(0, 64);
  const l = (left.match(/([^\p{M}])\p{M}*$/u) || [])[1] || '';
  const r = (right.match(/^./u) || [''])[0];
  const cjk = /[\p{Script=Han}\p{Script=Hiragana}\p{Script=Katakana}]/u;
  const word = /[\p{Script=Latin}\p{N}]/u;
  const widePunct = /[。，、：；？！…—～《》〈〉【】〔〕（）「」『』“”‘’·]/u;
  if (widePunct.test(l) || widePunct.test(r)) return a + b;
  if (/^[,.;:!?%)}\]]/u.test(right) || /[({\[]$/u.test(left)) return a + b;
  if (/^[\p{M}\u200d]/u.test(right) || l === '\u200d') return a + b;
  // 数字、首字母缩写及明确的链接续段优先于句末标点。
  if (/\d[.:]$/u.test(left) && /^\d/u.test(right)) return a + b;
  if (/\d,$/u.test(left) && /^\d{3}(?:\D|$)/u.test(right)) return a + b;
  if (/(?:^|[^a-z])[a-z]\.$/iu.test(left) && /^[a-z]\./iu.test(right)) return a + b;
  if (/(?:https?|ftp):$/iu.test(left) && /^\/\//u.test(right)) return a + b;
  if (/^https?:\/\/\S*[?&#=/:]$/iu.test(a)) return a + b;
  if (/^https?:\/\/\S+$/iu.test(a) && /^[/#&=]/u.test(right)) return a + b;
  if (/^['"]$/u.test(l) && /(?:^|[\s([{])['"]$/u.test(left)) return a + b;
  if (r === "'" && /^'(?:s|t|ll|d|m|ve|re)\b/iu.test(right)) return a + b;
  if (l === "'" && /^(?:s|t|ll|d|m|ve|re)\b/iu.test(right)) return a + b;
  if ((word.test(l) && cjk.test(r)) || (cjk.test(l) && word.test(r))) {
    return join(mixed ? ' ' : '');
  }
  if (cjk.test(l) && cjk.test(r)) return a + b;
  if (/[.,:;!?]/u.test(l) && (word.test(r) || cjk.test(r) || /[([{'"$]/u.test(r))) return join(' ');
  if ((word.test(l) || /[)}\]%"']/u.test(l)) && (word.test(r) || /[([{]/u.test(r))) return join(' ');
  if (word.test(l) && /^["'][\p{Script=Latin}\p{N}]/u.test(right)) return join(' ');
  return a + b;
}
