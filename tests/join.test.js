// node tests/join.test.js
const assert = require('node:assert/strict');
const vm = require('node:vm');
const fs = require('node:fs');
const path = require('node:path');
const context = {URL};
vm.runInNewContext(fs.readFileSync(path.join(__dirname, '../extension/join.js'), 'utf8'), context);
const {joinText} = context;
const cases = {
  English: [
    ['Hello','world','Hello world'], ['café','noir','café noir'],
    ['cafe\u0301','au lait','cafe\u0301 au lait'], ['e','\u0301','e\u0301'],
    ['A9','model','A9 model'], ['hello,','world','hello, world'],
    ['This works.','Next','This works. Next'], ['done?','Yes!','done? Yes!'],
    ['one;','two','one; two'], ['name:','Ada','name: Ada'], ['end!','Next','end! Next'],
    ['done','!','done!'], ['5','%','5%'], ['90%','certain','90% certain'],
    ['see','(A)','see (A)'], ['see (','A','see (A'], ['x',')','x)'],
    ['(x)','is','(x) is'], ['[','test','[test'], ['x',']','x]'],
    ['“说','”','“说”'], ['He said','"hello"','He said "hello"'],
    ['"','Hi','"Hi'], ['"Hi','"','"Hi"'], ['"Hi"','again','"Hi" again'],
    ["let","'s","let's"], ["don'","t","don't"], ['you','’re','you’re'],
    ['U.','S.','U.S.'], ['e.','g.','e.g.'], ['Dr.','Lee','Dr. Lee'],
    ['U.S.','data','U.S. data'], ['well-','being','well-being']
  ],
  CJK: [
    ['你好','世界','你好世界'], ['你好，','world','你好，world'],
    ['Hello','，你好','Hello，你好'], ['你好','！','你好！'],
    ['Hello,','世界','Hello, 世界'], ['《','三体','《三体'], ['三体》','作者','三体》作者'],
    ['用','AI','用 AI'], ['AI','研究','AI 研究'], ['用','AI','用AI','smart',false],
    ['2026','年','2026 年'], ['第','3','第3','smart',false],
    ['2026','年','2026年','smart',false], ['第','3','第 3'],
    ['𠮷','野','𠮷野'], ['𠮷','test','𠮷 test'], ['第3','章','第3 章'],
    ['人','工智能','人工智能'], ['A','B','A B','smart',false]
  ],
  URLsAndNumbers: [
    ['https://a.test','https://b.test','https://a.test\nhttps://b.test'],
    ['http://a.test/#z','https://例子.测试/路径','http://a.test/#z\nhttps://例子.测试/路径'],
    ['http:','//host','http://host'], ['https://','example.test','https://example.test'],
    ['https://a.test','/foo','https://a.test/foo'], ['https://a.test?','k=1','https://a.test?k=1'],
    ['https://a.test#','heading','https://a.test#heading'],
    ['https://a.test','is up','https://a.test is up'],
    ['See https://a.test','https://b.test','See https://a.test https://b.test'],
    ['hello@','example.org','hello@example.org'], ['price','3.14','price 3.14'],
    ['3.','14','3.14'], ['3','.14','3.14'], ['11:','45','11:45'], ['1,','234','1,234']
  ],
  whitespaceAndEmoji: [
    ['a ',' b','a  b'], ['a','\tb','a\tb'], ['a\u00a0','b','a\u00a0b'],
    ['a','　b','a　b'], ['a\n\n','b','a\n\nb'], ['a','\r\nb','a\r\nb'],
    [' a \t x','y  z ',' a \t x y  z '], ['我爱','❤️','我爱❤️'], ['👩‍','💻','👩‍💻'],
    ['👍','🏽','👍🏽'], ['🇨','🇳','🇨🇳'], ['👩‍💻','你好','👩‍💻你好'],
    ['你好','👨‍👩‍👧','你好👨‍👩‍👧'], ['😄','😄','😄😄'], ['a','a','a a']
  ],
  explicit: [
    ['a','b','ab','raw'], ['中','文','中 文','space'], ['甲 ','乙','甲 乙','space'],
    ['A','B','A, B','comma'], ['A',' B','A, B','comma'], ['A','B','A\nB','line'],
    ['A\n','B','A\nB','line'], ['A','\r\nB','A\r\nB','line'],
    ['A\r','\nB','A\r\nB','line'], ['A\n','\nB','A\n\nB','line'],
    ['A','B','A\n\nB','blank'], ['A\n','B','A\n\nB','blank'],
    ['A','\nB','A\n\nB','blank'], ['A\n','\nB','A\n\nB','blank'],
    ['A\r\n','\r\nB','A\r\n\r\nB','blank'], ['A\r','\nB','A\r\n\nB','blank'],
    ['A\n\n\n','B','A\n\n\nB','blank']
  ]
};
let exact = 0;
for (const [name, group] of Object.entries(cases)) {
  for (const [a,b,want,mode,mixed] of group) {
    assert.equal(joinText(a,b,mode,mixed), want, JSON.stringify({name,a,b,want,mode,mixed}));
    exact++;
  }
  console.log(name, group.length);
}
let checks = 0;
const fragments = ['', 'a', 'b', '你好', '测试2', '，', '3.', ' . ', '1', '\t', '\n',
                   '\r\n', '💬', '🍏a', '🧑‍🔬', 'https://a.test', 'e\u0301','\u00a0', '\u200d', '🙂‍↕️'];
for (const mode of ['smart','space','raw','line','blank','comma']) {
  for (const mixed of [true, false]) for (const a of fragments) for (const b of fragments) {
    const result = joinText(a,b,mode,mixed);
    assert.ok(result.startsWith(a) && result.endsWith(b) && result.length >= a.length+b.length);
    const inserted = result.slice(a.length, result.length-b.length);
    assert.ok(['', '\n', '\n\n', ' ', ',', ', '].includes(inserted));
    if (!a || !b || mode === 'raw') assert.equal(inserted, '');
    if (mode === 'smart' && (/\s$/u.test(a) || /^\s/u.test(b))) assert.equal(inserted, '');
    checks++;
  }
}
console.log('PASS', exact, 'examples +', checks, 'preservation checks');
