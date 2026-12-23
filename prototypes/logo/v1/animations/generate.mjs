import { readFileSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const folder = dirname(fileURLToPath(import.meta.url));
const source = readFileSync(join(folder, '../app-logo.svg'), 'utf8');
const path = source.match(/<path d="([^"]+)"/)[1];
const color = source.match(/stroke="([^"]+)"/)[1];
const variants = [];
const add = (name, category, duration, frames, mode = 'whole') => variants.push({ name, category, duration, frames, mode });

add('一笔成形', '描线', 4.8, '0%,8%{stroke-dashoffset:1;opacity:0}12%{opacity:1}65%,88%{stroke-dashoffset:0;opacity:1}100%{stroke-dashoffset:0;opacity:0}', 'draw');
add('逆向落笔', '描线', 4.8, '0%,8%{stroke-dashoffset:-1;opacity:0}12%{opacity:1}65%,88%{stroke-dashoffset:0;opacity:1}100%{opacity:0}', 'draw');
add('长短对话', '描线', 5, '0%,5%{stroke-dasharray:0 1}55%,85%{stroke-dasharray:1 0}100%{stroke-dasharray:0 1}', 'draw');
add('追光笔尖', '描线', 4, '0%{stroke-dashoffset:1}100%{stroke-dashoffset:-1}', 'dash');
add('墨迹渐浓', '描线', 4.5, '0%,5%{stroke-dashoffset:1;stroke-width:3;opacity:.1}60%,85%{stroke-dashoffset:0;stroke-width:12;opacity:1}100%{stroke-dashoffset:0;opacity:0}', 'draw');

add('水平晨光', '光泽', 4, '0%,15%{transform:translateX(-130px)}70%,100%{transform:translateX(130px)}', 'light-x');
add('垂直流光', '光泽', 4.5, '0%,10%{transform:translateY(-130px)}75%,100%{transform:translateY(130px)}', 'light-y');
add('斜照银线', '光泽', 4.8, '0%,15%{transform:translateX(-150px) rotate(-35deg)}75%,100%{transform:translateX(150px) rotate(-35deg)}', 'light-x');
add('双重闪耀', '光泽', 5, '0%,8%{transform:translateX(-130px);opacity:0}12%,40%{opacity:.8}48%{transform:translateX(130px);opacity:0}50%{transform:translateX(-130px);opacity:0}55%,80%{opacity:.45}90%,100%{transform:translateX(130px);opacity:0}', 'light-x');
add('月面光晕', '光泽', 5, '0%,100%{transform:translate(-55px,35px) scale(.4);opacity:0}35%{opacity:.85}65%{transform:translate(35px,-30px) scale(1.3);opacity:.65}85%{opacity:0}', 'light-disc');

add('轻轻呼吸', '微动', 4, '0%,100%{transform:scale(1);opacity:.85}50%{transform:scale(1.035);opacity:1}');
add('浮在空气', '微动', 5, '0%,100%{transform:translateY(2px)}50%{transform:translateY(-4px)}');
add('温柔点头', '微动', 4.5, '0%,70%,100%{transform:rotate(0)}25%{transform:rotate(-4deg)}45%{transform:rotate(2deg)}');
add('重心游移', '微动', 6, '0%,100%{transform:translate(0,0)}25%{transform:translate(3px,-2px)}50%{transform:translate(0,-4px)}75%{transform:translate(-3px,-2px)}');
add('细线心跳', '微动', 4, '0%,60%,100%{stroke-width:12}20%{stroke-width:13.5}35%{stroke-width:11.5}45%{stroke-width:12.7}');

add('弹性落地', '弹性', 4.5, '0%,5%{transform:translateY(-45px) scale(.8);opacity:0}30%{transform:translateY(5px) scale(1.12,.84);opacity:1}42%{transform:translateY(-5px) scale(.95,1.05)}55%,85%{transform:translateY(0) scale(1)}100%{opacity:0}');
add('蓄力舒展', '弹性', 4, '0%,100%{transform:scale(1)}20%{transform:scale(1.12,.75)}40%{transform:scale(.92,1.12)}60%{transform:scale(1.02,.98)}80%{transform:scale(1)}');
add('拨弦回正', '弹性', 5, '0%,10%{transform:skewX(0)}25%{transform:skewX(-12deg)}38%{transform:skewX(8deg)}50%{transform:skewX(-4deg)}62%{transform:skewX(2deg)}75%,100%{transform:skewX(0)}');
add('小步跃起', '弹性', 4, '0%,15%,80%,100%{transform:translateY(0)}25%{transform:translateY(3px) scale(1.06,.94)}45%{transform:translateY(-13px) scale(.98,1.02)}65%{transform:translateY(2px) scale(1.04,.96)}');
add('侧向弹入', '弹性', 4.5, '0%,5%{transform:translateX(-70px);opacity:0}35%{transform:translateX(7px);opacity:1}48%{transform:translateX(-3px)}60%,85%{transform:translateX(0)}100%{opacity:0}');

add('纸面翻开', '转场', 5, '0%,10%{transform:scaleX(0);opacity:.2}45%,85%{transform:scaleX(1);opacity:1}100%{transform:scaleX(0);opacity:0}');
add('纵向展开', '转场', 5, '0%,10%{transform:scaleY(0);opacity:0}45%,85%{transform:scaleY(1);opacity:1}100%{transform:scaleY(0);opacity:0}');
add('半周归位', '转场', 5.5, '0%,8%{transform:rotate(-180deg) scale(.6);opacity:0}55%,85%{transform:rotate(0) scale(1);opacity:1}100%{opacity:0}');
add('镜面掠过', '转场', 5, '0%,20%,80%,100%{transform:scaleX(1)}42%{transform:scaleX(0)}60%{transform:scaleX(-1)}70%{transform:scaleX(0)}');
add('焦点靠近', '转场', 5, '0%,10%{transform:scale(.5);filter:blur(5px);opacity:0}55%,85%{transform:scale(1);filter:blur(0);opacity:1}100%{opacity:0}');

add('向外回响', '回声', 4, '0%{transform:scale(1);opacity:.45}80%,100%{transform:scale(1.4);opacity:0}', 'echo');
add('向心聚合', '回声', 4.5, '0%{transform:scale(1.4);opacity:0}20%{opacity:.25}80%,100%{transform:scale(1);opacity:0}', 'echo');
add('横向和声', '回声', 5, '0%,100%{transform:translateX(0);opacity:0}40%{transform:translateX(10px);opacity:.22}75%{transform:translateX(-10px);opacity:.1}', 'echo');
add('上升残影', '回声', 4, '0%{transform:translateY(9px);opacity:0}20%{opacity:.22}85%,100%{transform:translateY(-15px);opacity:0}', 'echo');
add('错位重合', '回声', 5, '0%,100%{transform:rotate(0);opacity:0}30%{transform:rotate(-10deg);opacity:.2}60%{transform:rotate(10deg);opacity:.18}85%{transform:rotate(0);opacity:0}', 'echo');

add('三段合奏', '重组', 5, '0%,8%{transform:translateY(22px);opacity:0}48%,85%{transform:translateY(0);opacity:1}100%{opacity:0}', 'slice-y');
add('左右归巢', '重组', 5, '0%,8%{transform:translateX(-25px);opacity:0}48%,85%{transform:translateX(0);opacity:1}100%{opacity:0}', 'slice-x');
add('百叶开合', '重组', 5.5, '0%,8%{transform:scaleY(.05);opacity:0}48%,82%{transform:scaleY(1);opacity:1}100%{transform:scaleY(.05);opacity:0}', 'slice-y');
add('拼图回位', '重组', 5.5, '0%,8%{transform:translate(15px,-15px) rotate(12deg);opacity:0}52%,82%{transform:translate(0,0) rotate(0);opacity:1}100%{opacity:0}', 'tiles');
add('阶梯入场', '重组', 5, '0%,8%{transform:translate(-18px,18px);opacity:0}52%,85%{transform:translate(0,0);opacity:1}100%{opacity:0}', 'slice-x');

add('从左揭幕', '显影', 2.8, '0%,4%{clip-path:inset(0 100% 0 0)}42%,82%{clip-path:inset(0 0 0 0)}100%{clip-path:inset(0 0 0 100%)}', 'reveal-x-base');
add('从上显影', '显影', 5, '0%,8%{clip-path:inset(0 0 100% 0)}55%,85%{clip-path:inset(0 0 0 0)}100%{clip-path:inset(100% 0 0 0)}', 'reveal-y');
add('圆心绽放', '显影', 5, '0%,8%{clip-path:circle(0% at 50% 50%)}55%,85%{clip-path:circle(80% at 50% 50%)}100%{clip-path:circle(0% at 50% 50%)}', 'reveal-disc');
add('斜切揭晓', '显影', 5.2, '0%,8%{clip-path:polygon(0 0,0 0,0 0)}55%,85%{clip-path:polygon(0 0,200% 0,0 200%)}100%{clip-path:polygon(100% 100%,100% 100%,100% 100%)}', 'reveal-x');
add('中央开窗', '显影', 5, '0%,8%{clip-path:inset(0 50% 0 50%)}55%,85%{clip-path:inset(0 0 0 0)}100%{clip-path:inset(0 50% 0 50%)}', 'reveal-x');

add('光点巡游', '节奏', 4, '0%{offset-distance:0%;opacity:0}10%,90%{opacity:1}100%{offset-distance:100%;opacity:0}', 'dot');
add('双点接力', '节奏', 5, '0%{offset-distance:0%;opacity:0}10%,80%{opacity:1}100%{offset-distance:100%;opacity:0}', 'dots');
add('圆点流动', '节奏', 5, '0%{stroke-dasharray:0 .08;stroke-dashoffset:0}45%{stroke-dasharray:0 .08;stroke-dashoffset:-1}65%,90%{stroke-dasharray:1 0;stroke-dashoffset:-1}100%{stroke-dasharray:0 .08;stroke-dashoffset:-1}', 'rhythm');
add('虚实交织', '节奏', 5, '0%,100%{stroke-dasharray:.035 .055;stroke-dashoffset:0}50%{stroke-dasharray:.15 .02;stroke-dashoffset:-.5}', 'rhythm');
add('波峰脉冲', '节奏', 4.5, '0%,100%{stroke-dasharray:.05 .95;stroke-dashoffset:1;stroke-width:8}50%{stroke-dasharray:.2 .8;stroke-dashoffset:0;stroke-width:14}', 'dash');

add('柔焦苏醒', '质感', 5, '0%,8%{filter:blur(4px);opacity:.15}55%,85%{filter:blur(0);opacity:1}100%{filter:blur(4px);opacity:.15}');
add('细线变奏', '质感', 5, '0%,100%{stroke-width:4;opacity:.65}50%,75%{stroke-width:12;opacity:1}');
add('柔光律动', '质感', 4.5, '0%,100%{filter:drop-shadow(0 0 0 #5a45c600)}50%{filter:drop-shadow(0 0 4px #5a45c655)}');
add('丝带倾舞', '质感', 6, '0%,100%{transform:skewY(0) scale(1)}25%{transform:skewY(6deg) scale(.98,1.02)}50%{transform:skewY(0) scale(1)}75%{transform:skewY(-6deg) scale(1.02,.98)}');
add('安静定格', '质感', 7, '0%,8%{opacity:0;transform:translateY(6px);filter:blur(2px)}30%,88%{opacity:1;transform:translateY(0);filter:blur(0)}100%{opacity:0;transform:translateY(0);filter:blur(0)}');

add('墨滴醒来', '新作·显影', 3, '0%,6%{clip-path:circle(3% at 28% 82%);opacity:.5}48%,82%{clip-path:circle(110% at 28% 82%);opacity:1}100%{clip-path:circle(3% at 28% 82%);opacity:.5}', 'reveal-disc');
add('双向会合', '新作·重组', 3, '0%,8%{transform:translateX(calc(var(--side) * 22px));opacity:0}38%{transform:translateX(calc(var(--side) * -2px));opacity:1}52%,84%{transform:translateX(0);opacity:1}100%{transform:translateX(calc(var(--side) * 22px));opacity:0}', 'halves');
add('螺旋归心', '新作·轻舞', 3, '0%,6%{transform:rotate(-110deg) scale(.18);opacity:0}42%{transform:rotate(5deg) scale(1.04);opacity:1}56%,84%{transform:rotate(0) scale(1);opacity:1}100%{transform:rotate(45deg) scale(.18);opacity:0}');
add('折扇轻启', '新作·重组', 3, '0%,5%{transform:rotate(-25deg) scaleY(.15);opacity:0}40%,76%{transform:rotate(0) scaleY(1);opacity:1}100%{transform:rotate(15deg) scaleY(.15);opacity:0}', 'slice-y');
add('星芒点亮', '新作·光影', 3, '0%,12%,100%{transform:scale(.1);opacity:0}30%{transform:scale(1.1);opacity:.8}48%{transform:scale(.7);opacity:.45}65%,90%{transform:scale(1.4);opacity:0}', 'spark');
add('彗尾绕行', '新作·光影', 3, '0%{stroke-dashoffset:1;opacity:0}8%,88%{opacity:1}100%{stroke-dashoffset:-1;opacity:0}', 'comet');
add('丝线穿针', '新作·显影', 3, '0%,5%{stroke-dasharray:.12 .88;stroke-dashoffset:1;stroke-width:3}38%{stroke-dasharray:.12 .88;stroke-dashoffset:0;stroke-width:4}62%,84%{stroke-dasharray:1 0;stroke-dashoffset:0;stroke-width:12}100%{stroke-dasharray:.12 .88;stroke-dashoffset:-1;stroke-width:3}', 'draw');
add('纸片合拢', '新作·重组', 3, '0%,5%{transform:translate(12px,12px) rotate(-18deg) scale(.7);opacity:0}42%,76%{transform:translate(0,0) rotate(0) scale(1);opacity:1}100%{transform:translate(-12px,-12px) rotate(18deg) scale(.7);opacity:0}', 'tiles');
add('月弧相伴', '新作·光影', 3, '0%{transform:rotate(0)}100%{transform:rotate(360deg)}', 'orbit');
add('水纹留白', '新作·光影', 3, '0%,5%{transform:scale(.4);opacity:0;stroke-width:2}18%{opacity:.45}78%,100%{transform:scale(1.2);opacity:0;stroke-width:.5}', 'ripples');
add('轻叩回声', '新作·轻舞', 3, '0%,100%{transform:translate(0,0) scale(1);opacity:0}32%{transform:translate(4px,-4px) scale(1.08);opacity:.22}75%{transform:translate(8px,-8px) scale(1.16);opacity:0}', 'echo');
add('钟摆回正', '新作·轻舞', 3, '0%,12%,86%,100%{transform:rotate(0)}28%{transform:rotate(-12deg)}44%{transform:rotate(8deg)}59%{transform:rotate(-4deg)}72%{transform:rotate(1.5deg)}', 'pendulum');
add('镜中相逢', '新作·重组', 3, '0%,6%{transform:scaleX(.08);opacity:0}35%{transform:scaleX(-1);opacity:.35}48%{transform:scaleX(.08);opacity:.5}66%,86%{transform:scaleX(1);opacity:1}100%{transform:scaleX(.08);opacity:0}');
add('雨后清晰', '新作·显影', 3, '0%,8%{clip-path:inset(100% 0 0 0);filter:blur(3px);opacity:.3}50%,84%{clip-path:inset(0 0 0 0);filter:blur(0);opacity:1}100%{clip-path:inset(0 0 100% 0);filter:blur(3px);opacity:.3}', 'reveal-y');
add('书页折角', '新作·重组', 3, '0%,8%{transform:translateY(calc(var(--side) * 12px)) skewX(calc(var(--side) * 18deg));opacity:0}48%,84%{transform:translateY(0) skewX(0);opacity:1}100%{transform:translateY(calc(var(--side) * -12px)) skewX(calc(var(--side) * -18deg));opacity:0}', 'halves-y');
add('绸带飘落', '新作·轻舞', 3, '0%,6%{transform:translate(-8px,-16px) rotate(-8deg) skewY(8deg);opacity:0}28%{transform:translate(4px,-7px) rotate(5deg) skewY(-5deg);opacity:1}48%{transform:translate(-2px,1px) rotate(-2deg) skewY(2deg)}64%,86%{transform:translate(0,0) rotate(0) skewY(0);opacity:1}100%{transform:translate(4px,12px) rotate(4deg) skewY(-4deg);opacity:0}');
add('细雨成字', '新作·显影', 3, '0%,6%{stroke-dasharray:.005 .08;stroke-width:2;opacity:.25}35%{stroke-dasharray:.025 .04;stroke-width:5;opacity:.7}62%,86%{stroke-dasharray:1 0;stroke-width:12;opacity:1}100%{stroke-dasharray:.005 .08;stroke-width:2;opacity:.25}', 'rhythm');
add('暖光掠影', '新作·光影', 3, '0%,8%{transform:translate(-70px,25px) rotate(-25deg);opacity:0}22%{opacity:.8}65%{transform:translate(70px,-25px) rotate(-25deg);opacity:.8}80%,100%{transform:translate(70px,-25px) rotate(-25deg);opacity:0}', 'light-x');
add('落款轻印', '新作·轻舞', 3, '0%,8%{transform:scale(1.25);opacity:0;stroke-width:6}30%{transform:scale(.94);opacity:1;stroke-width:13}44%,86%{transform:scale(1);opacity:1;stroke-width:12}100%{transform:scale(1);opacity:0;stroke-width:12}');
add('弦月开窗', '新作·显影', 3, '0%,6%{clip-path:ellipse(0% 65% at 0% 50%)}48%,84%{clip-path:ellipse(130% 100% at 0% 50%)}100%{clip-path:ellipse(0% 65% at 100% 50%)}', 'reveal-disc');

function svg(variant, prefix) {
  const { name, duration, frames, mode } = variant;
  const use = (attributes = '') => `<use href="#${prefix}-shape" ${attributes}/>`;
  const animated = (content, delay = 0) => `<g class="motion" style="animation-delay:calc(${delay}s * var(--pace,1))">${content}</g>`;
  let definitions = `<path id="${prefix}-shape" d="${path}" pathLength="1"/>`;
  let body;
  let extra = '';
  if (mode === 'pendulum') {
    extra = '.motion{transform-origin:-27px -36px!important}';
    body = animated(use());
  } else if (mode.startsWith('halves')) {
    body = [-1, 1].map(side => {
      const bounds = mode === 'halves-y' ? [-60, side < 0 ? -60 : 0, 120, 60] : [side < 0 ? -60 : 0, -60, 60, 120];
      definitions += `<clipPath id="${prefix}-half-${side}"><rect x="${bounds[0]}" y="${bounds[1]}" width="${bounds[2]}" height="${bounds[3]}"/></clipPath>`;
      return `<g style="--side:${side}">${animated(`<g clip-path="url(#${prefix}-half-${side})">${use()}</g>`)}</g>`;
    }).join('');
  } else if (mode === 'spark') {
    body = use() + [[31,-28],[-30,34],[9,-6]].map(([x,y], index) => `<g transform="translate(${x} ${y})" stroke-width="1.5">${animated('<path d="M-8 0H8M0-8V8M-4-4L4 4M-4 4L4-4"/>', -index * .55)}</g>`).join('');
  } else if (mode === 'comet') {
    body = use('opacity=".3"') + [0, 1, 2].map(index => `<g stroke-width="${8 - index * 2}" opacity="${1 - index * .3}">${animated(use(), -index * .09)}</g>`).join('');
    extra = '.motion{stroke-dasharray:.075 .925}';
  } else if (mode === 'orbit') {
    body = use() + `<g stroke-width="1.2">${animated('<ellipse rx="48" ry="48" stroke-dasharray="50 252" opacity=".45"/><circle cx="48" r="2.5" fill="' + color + '" stroke="none"/>')}</g>`;
  } else if (mode === 'ripples') {
    body = use() + [0, 1].map(index => animated('<circle r="43"/>', -index * 1.5)).join('');
  } else if (mode === 'whole') body = animated(use());
  else if (['draw', 'dash', 'rhythm'].includes(mode)) {
    extra = mode === 'draw' ? '.motion{stroke-dasharray:1;stroke-dashoffset:0}' : mode === 'dash' ? `.motion{stroke-dasharray:.12 .88;stroke:${color}}` : '.motion{stroke-dasharray:.035 .055}';
    body = (mode === 'dash' ? use('opacity=".32"') : '') + animated(use());
  } else if (mode.startsWith('light')) {
    definitions += `<clipPath id="${prefix}-ink">${use('stroke-width="12"')}</clipPath><mask id="${prefix}-mask" maskUnits="userSpaceOnUse" x="-60" y="-60" width="120" height="120"><g stroke="white" fill="none" stroke-width="12">${use()}</g></mask>`;
    const light = mode === 'light-disc' ? '<circle r="28"/>' : mode === 'light-y' ? '<rect x="-90" y="-8" width="180" height="16"/>' : '<rect x="-8" y="-90" width="16" height="180"/>';
    body = use() + `<g mask="url(#${prefix}-mask)" fill="#eee9ff" stroke="none">${animated(light)}</g>`;
  } else if (mode === 'echo') {
    body = animated(use('stroke-width="6"'), -duration / 3) + animated(use('stroke-width="8"'), -duration * 2 / 3) + use();
  } else if (mode.startsWith('slice') || mode === 'tiles') {
    const pieces = mode === 'tiles' ? [[-60,-60,60,60],[0,-60,60,60],[-60,0,60,60],[0,0,60,60]] : Array.from({length:4}, (_, index) => mode === 'slice-y' ? [-60,-60 + index * 30,120,30] : [-60 + index * 30,-60,30,120]);
    body = pieces.map(([x,y,width,height], index) => {
      definitions += `<clipPath id="${prefix}-piece-${index}"><rect x="${x}" y="${y}" width="${width}" height="${height}"/></clipPath>`;
      return animated(`<g clip-path="url(#${prefix}-piece-${index})">${use()}</g>`, index * .14);
    }).join('');
  } else if (mode.startsWith('reveal')) {
    extra = '.motion{transform-box:view-box}';
    body = (mode === 'reveal-x-base' ? use('opacity=".24"') : '') + animated(use());
  } else {
    extra = `.motion{offset-path:path('${path}');offset-rotate:0deg;fill:#eee9ff;stroke:none}`;
    body = use() + animated('<circle r="4"/>') + (mode === 'dots' ? animated('<circle r="3"/>', -duration / 2) : '');
  }
  return `<svg xmlns="http://www.w3.org/2000/svg" viewBox="-60 -60 120 120" role="img" aria-labelledby="${prefix}-title">
<title id="${prefix}-title">${name}</title>
<style>
@keyframes ${prefix}-play{${frames}}
#${prefix}-art .motion{animation:${prefix}-play calc(${duration}s * var(--pace,1)) cubic-bezier(.4,0,.2,1) infinite;transform-origin:0px 0px}
${extra.replaceAll('.motion', `#${prefix}-art .motion`)}
#${prefix}-still{display:none}
@media(prefers-reduced-motion:reduce){#${prefix}-art{display:none}#${prefix}-art .motion{animation:none}#${prefix}-still{display:inline}}
</style>
<defs>${definitions}</defs>
<g fill="none" stroke="${color}" stroke-width="12" stroke-linejoin="round" stroke-linecap="round"><g id="${prefix}-art">${body}</g><g id="${prefix}-still">${use()}</g></g>
</svg>`;
}

const retained = new Set(['01', '02', '03', '04', '36', '41', '43', '47', '57', '67']);
const catalog = variants.map((variant, index) => ({ ...variant, id: String(index + 1).padStart(2, '0') }))
.filter(variant => retained.has(variant.id)).map((variant, index) => {
  const legacyId = variant.id;
  const id = String(index + 1).padStart(2, '0');
  const duration = 3;
  const markup = svg({ ...variant, duration }, `a${id}`);
  writeFileSync(join(folder, `${id}.svg`), markup + '\n');
  return { ...variant, duration, id, legacyId, markup };
});
const categories = [...new Set(catalog.map(variant => variant.category))];
const cards = catalog.map(item => `<article data-category="${item.category}" data-id="${item.id}"><button class="preview" aria-label="放大 ${item.id} ${item.name}">${item.markup}</button><footer><span><small>${item.id}</small> ${item.name}</span><button class="favorite" aria-label="收藏 ${item.id} ${item.name}" aria-pressed="false" title="收藏">☆</button></footer></article>`).join('\n');
writeFileSync(join(folder, 'index.html'), `<!doctype html>
<html lang="zh-CN"><head><meta charset="UTF-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Peony AI · Logo 动画</title>
<style>
:root{font-family:"Avenir Next","PingFang SC",sans-serif;color:#252329;background:#f5f5f7;--pace:1}*{box-sizing:border-box}body{margin:0}header{padding:28px 32px 20px;border-bottom:1px solid #dcdbe0;background:#fff}h1{font-size:24px;margin:0 0 20px;font-weight:600}nav{display:flex;align-items:center;gap:18px;flex-wrap:wrap}button,select,input{font:inherit}button,select{cursor:pointer}button{color:inherit}select{padding:7px;background:transparent;border:1px solid #c6c4cc;border-radius:4px}label{display:flex;align-items:center;gap:7px;font-size:14px}input[type=range]{width:100px;accent-color:#5a45c6}button:focus-visible,a:focus-visible,select:focus-visible{outline:3px solid #9481e5;outline-offset:3px}.command{padding:8px 14px;background:transparent;border:1px solid #c6c4cc;border-radius:4px}#count{margin-left:auto;font-size:14px;color:#737079}main{padding:24px 32px 40px;display:grid;grid-template-columns:repeat(auto-fill,minmax(180px,1fr));gap:18px}article{min-width:0;background:#fff;border:1px solid #e0dfe4;border-radius:6px;overflow:hidden}article[hidden]{display:none}.preview{display:block;border:0;background:transparent;width:100%;aspect-ratio:1;padding:25px}.preview svg{width:100%;height:100%;display:block}footer{padding:8px 12px 12px;display:flex;align-items:center;justify-content:space-between;gap:5px;font-size:14px}small{color:#87838e;font-size:12px}.favorite{border:0;background:transparent;font-size:22px;width:32px;height:32px;padding:0}.favorite[aria-pressed=true]{color:#5a45c6}body.paused .motion,article.sleeping .motion{animation-play-state:paused!important}body.dark{background:#19181d;color:#e8e6ed}body.dark header,body.dark article,body.dark dialog{background:#242329;border-color:#3c3a44}body.dark select{color:inherit}body.dark option{background:#242329}.compact .preview{padding:0;display:grid;place-items:center}.compact .preview svg{width:32px;height:32px}dialog{width:min(580px,calc(100% - 32px));padding:20px;border:1px solid #ccc;border-radius:6px;background:white;color:inherit}dialog::backdrop{background:#17141e99}dialog header{padding:0 0 12px;display:flex;align-items:center;justify-content:space-between;border:0;background:none}dialog h2{margin:0;font-size:18px}#large{width:100%;aspect-ratio:1;padding:30px}#large svg{width:100%;height:100%}dialog a{color:#8066d7}dialog .bottom{display:flex;justify-content:space-between;align-items:center}button:hover{background:#8888880c}@media(max-width:600px){header{padding:20px 16px}main{padding:16px;grid-template-columns:repeat(2,minmax(0,1fr));gap:10px}nav{gap:12px}#count{margin-left:0}.preview{padding:16px}footer{padding:5px 8px;font-size:12px}h1{font-size:21px}}
</style></head><body>
<header><h1>Peony AI · Logo 动画</h1><nav><select id="category" aria-label="动画分类"><option value="">全部效果</option>${categories.map(category => `<option>${category}</option>`).join('')}</select><button id="pause" class="command" aria-pressed="false">暂停</button><button id="restart" class="command">重播</button><label>速度 <input id="speed" type="range" min="0.5" max="2" step="0.25" value="1"><output id="speed-value">1×</output></label><label><input id="dark" type="checkbox">深色底</label><label><input id="compact" type="checkbox">32 px</label><label><input id="saved" type="checkbox">仅收藏</label><span id="count">${catalog.length} 套</span></nav></header>
<main>${cards}</main>
<dialog aria-labelledby="caption"><header><h2 id="caption"></h2><button id="close" class="command">关闭</button></header><div id="large"></div><div class="bottom"><a id="open" target="_blank" rel="noopener">打开 SVG</a><button id="replay" class="command">重播</button></div></dialog>
<script>
const items = ${JSON.stringify(catalog.map(({id,name,category}) => ({id,name,category})))};
const cards = [...document.querySelectorAll('article')];
const dialog = document.querySelector('dialog');
const favorites = new Set();
const favoriteKey = 'peony-logo-animation-favorites-v4';
const previousIds = {'01':'01','02':'02','03':'03','04':'04','05':'05','06':'06','07':'07','08':'08','15':'09','25':'10'};
const previousV2Ids = {'01':'01','02':'02','03':'03','04':'04','06':'05','07':'06','08':'07','09':'08'};
const legacyIds = ${JSON.stringify(Object.fromEntries(catalog.map(({legacyId,id}) => [legacyId,id])))};
try {
  const saved = localStorage.getItem(favoriteKey);
  if (saved !== null) {
    for (const id of JSON.parse(saved)) favorites.add(id);
  } else {
    const previous = localStorage.getItem('peony-logo-animation-favorites-v3');
    const previousV2 = localStorage.getItem('peony-logo-animation-favorites-v2');
    const mapping = previous !== null ? previousIds : previousV2 !== null ? previousV2Ids : legacyIds;
    for (const id of JSON.parse(previous ?? previousV2 ?? localStorage.getItem('peony-logo-animation-favorites') ?? '[]')) {
      if (mapping[id]) favorites.add(mapping[id]);
    }
    localStorage.setItem(favoriteKey, JSON.stringify([...favorites]));
  }
} catch {}
function filter() {
  const category = document.querySelector('#category').value;
  const saved = document.querySelector('#saved').checked;
  for (const card of cards) card.hidden = !!((category && card.dataset.category !== category) || (saved && !favorites.has(card.dataset.id)));
  document.querySelector('#count').textContent = cards.filter(card => !card.hidden).length + ' 套';
}
function restart(root) { const animations = root.getAnimations({subtree:true}); for (const animation of animations) animation.currentTime = 0; }
const observer = new IntersectionObserver(entries => { for (const entry of entries) entry.target.classList.toggle('sleeping', !entry.isIntersecting); });
for (const card of cards) {
  observer.observe(card);
  const favorite = card.querySelector('.favorite');
  const update = () => { favorite.setAttribute('aria-pressed', favorites.has(card.dataset.id)); favorite.textContent = favorites.has(card.dataset.id) ? '★' : '☆'; };
  update();
  favorite.onclick = () => { const id = card.dataset.id; favorites.has(id) ? favorites.delete(id) : favorites.add(id); update(); try { localStorage.setItem(favoriteKey, JSON.stringify([...favorites])); } catch {} filter(); };
  card.querySelector('.preview').onclick = () => {
    const item = items.find(item => item.id === card.dataset.id);
    document.querySelector('#caption').textContent = item.id + ' ' + item.name;
    document.querySelector('#large').innerHTML = card.querySelector('svg').outerHTML.replaceAll('a' + item.id + '-', 'large' + item.id + '-');
    document.querySelector('#open').href = item.id + '.svg';
    dialog.showModal();
  };
}
document.querySelector('#category').onchange = filter;
document.querySelector('#saved').onchange = filter;
document.querySelector('#pause').onclick = event => { const paused = document.body.classList.toggle('paused'); event.target.textContent = paused ? '播放' : '暂停'; event.target.setAttribute('aria-pressed', paused); };
document.querySelector('#restart').onclick = () => restart(document.body);
document.querySelector('#replay').onclick = () => restart(document.querySelector('#large'));
document.querySelector('#speed').oninput = event => { const speed = Number(event.target.value); document.documentElement.style.setProperty('--pace', 1 / speed); document.querySelector('#speed-value').textContent = speed + '×'; };
for (const id of ['dark', 'compact']) document.querySelector('#' + id).onchange = event => document.body.classList.toggle(id, event.target.checked);
document.querySelector('#close').onclick = () => dialog.close();
dialog.addEventListener('click', event => { if (event.target === dialog) { const rect = dialog.getBoundingClientRect(); if (event.clientX < rect.left || event.clientX > rect.right || event.clientY < rect.top || event.clientY > rect.bottom) dialog.close(); } });
dialog.addEventListener('close', () => { document.querySelector('#large').replaceChildren(); });
</script></body></html>\n`);
console.log(`Generated ${catalog.length} standalone SVG animations and offline gallery`);