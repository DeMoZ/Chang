const O = JSON.parse(process.env.O || '{}');
const B = {L:100, baseHp:200, maxUnits:1500, perKind:400, maxEnemies:1500, h:1/32, wrongDmg:20, correctHeal:10, unlock:3,
  starEvery:10, starDmg:0.5, starHp:0.5, minHit:0.1, spread:16,
  baseCount:240, countPerWave:40, eRate:8, eRatePer:0.6, eRateMax:30, hpG:0.11, dmgG:0.07, bossEvery:5,
  cap:100, rankMult:1.2, rankCost:10, rankCostStep:5, maxRank:20, pW:0.5, pExp:1.5, pL:0.2, ...O};
const R = 4, G = 0.1;
const U = [
  {n:'Guard',   rate:R, max:20, dmg:0.5, hp:4.0, sp:8,  rg:2,  iv:1.0},
  {n:'Archer',  rate:R, max:20, dmg:0.7, hp:1.6, sp:8,  rg:18, iv:1.0},
  {n:'Twin',    rate:R, max:20, dmg:0.6, hp:4.0, sp:10, rg:2,  iv:0.5},
  {n:'Spear',   rate:R, max:15, dmg:1.8, hp:2.4, sp:8,  rg:14, iv:1.2, pierce:2},
  {n:'Net',     rate:R, max:15, dmg:1.0, hp:2.6, sp:8,  rg:12, iv:1.5, splash:1.5, maxT:6, slow:0.5, slowT:2},
  {n:'Blowgun', rate:R, max:15, dmg:0.5, hp:2.4, sp:8,  rg:16, iv:1.2, poison:1.2, poisonT:4},
  {n:'Drummer', rate:R, max:10, dmg:0,   hp:8.0, sp:8,  rg:15, iv:1.0, aura:15, auraBonus:0.4},
  {n:'Rocket',  rate:R, max:10, dmg:3.2, hp:2.6, sp:8,  rg:22, iv:2.5, splash:2, maxT:8},
];
const E = [
  {n:'Wisp',  from:1, w:1.0,  hp:1.2,  dmg:0.2, sp:6,   rg:2, iv:1, group:3, base:1},
  {n:'Krasue',from:3, w:0.6,  hp:2.0,  dmg:0.3, sp:11,  rg:2, iv:1, base:1},
  {n:'Pop',   from:5, w:0.4,  hp:4.5,  dmg:0.4, sp:5,   rg:2, iv:1, regen:0.4, base:1},
  {n:'Pret',  from:8, w:0.25, hp:12,   dmg:0.6, sp:3.5, rg:2, iv:1, base:3},
  {n:'Yak',   boss:true,      hp:400,  dmg:2,   sp:3,   rg:2.5, iv:1.2, armor:0.4, base:50, splash:2.5, maxT:10},
];
const T = [5,6,6,9,11,12,14,16];
const CORRECT_SAVE = 1.0;

function ustat(t, l, rank){ const u=U[t]; if(l<=0) return null; const stars=Math.floor(l/B.starEvery); const pm=Math.pow(B.rankMult,(rank||0));
  return {...u, rate:Math.min(u.rate*(1+G*(l-1)),u.max), dmg:u.dmg*(1+B.starDmg*stars)*pm, hp:u.hp*(1+B.starHp*stars)*pm}; }
function sequence(n){ const total=B.baseCount+B.countPerWave*(n-1); const types=E.filter(e=>!e.boss&&e.from<=n);
  const seq=[]; let bodies=0; const acc=types.map(()=>0); const wsum=types.reduce((s,e)=>s+e.w,0);
  while(bodies<total){ types.forEach((e,i)=>acc[i]+=e.w/wsum); let bi=0; acc.forEach((a,i)=>{if(a>acc[bi])bi=i}); acc[bi]-=1;
    const e=types[bi]; const g=Math.min(e.group||1,total-bodies); seq.push({e,g}); bodies+=g; }
  if(n%B.bossEvery===0) seq.push({e:E[4],g:1});
  return seq; }
function estat(e,n){ return {...e, hp:e.hp*Math.pow(1+B.hpG,n-1), dmg:e.dmg*Math.pow(1+B.dmgG,n-1)}; }
const hash=(id)=>((id*2654435761)>>>0);

let peak=0;
function battle(n, levels, ranks, policy, acc, st){
  const h=B.h; let base=B.baseHp; const seq=sequence(n); let si=0; let ep=0; const eRate=Math.min(B.eRate+B.eRatePer*(n-1),B.eRateMax);
  let units=[], enemies=[]; const up=new Array(8).fill(0); const kind=new Array(8).fill(0);
  let stats=levels.map((l,t)=>ustat(t,l,ranks[t]));
  let tier=policy?policy(levels):-1, think=tier>=0?T[tier]:1e9, answers=0, correct=0; let time=0; let id=1; let bossKilled=false;
  const capped=()=>!st.paid && levels.reduce((a,b)=>a+b,0)>=B.cap;
  for(let step=0; step<32*1200; step++){
    time+=h;
    if(policy && tier>=0 && !capped()){ think-=h; if(think<=0){ answers++; st.k++; const ok=(st.k%Math.round(1/(1-acc)))!==0;
        if(ok){ correct++; levels[tier]++; stats[tier]=ustat(tier,levels[tier],ranks[tier]); base=Math.min(B.baseHp,base+B.correctHeal); tier=policy(levels); think=T[tier]-CORRECT_SAVE; }
        else { base-=B.wrongDmg; think=T[tier]; } } }
    ep+=eRate*h;
    while(ep>=1 && si<seq.length && enemies.length+seq[si].g<=B.maxEnemies){ const s=seq[si++]; const q=estat(s.e,n);
      for(let i=0;i<s.g;i++) enemies.push({id:id++,p:-i*0.8,hp:q.hp,max:q.hp,d:q.dmg,iv:q.iv,rg:q.rg,sp:q.sp,cd:0,armor:q.armor||0,regen:q.regen||0,base:q.base,slowT:0,slow:0,poT:0,po:0,s:q,pend:0}); ep-=1; }
    if(ep>1) ep=1;
    for(let t=0;t<8;t++){ const s=stats[t]; if(!s) continue; up[t]+=s.rate*h;
      while(up[t]>=1 && units.length<B.maxUnits && kind[t]<B.perKind){ units.push({id:id++,t,p:B.L,hp:s.hp,d:s.dmg,iv:s.iv,rg:s.rg,sp:s.sp,cd:0,s,pend:0}); kind[t]++; up[t]-=1; } if(up[t]>1) up[t]=1; }
    enemies.sort((a,b)=>b.p-a.p); units.sort((a,b)=>a.p-b.p);
    peak=Math.max(peak,units.length+enemies.length);
    const fe=enemies[0], fu=units[0];
    const drums=units.filter(u=>u.s.aura).map(u=>u.p);
    const nearDrum=(u)=>{ for(const p of drums) if(Math.abs(p-u.p)<=15 && p!==u.p) return true; return false; };
    const cntE=(lim)=>{ let lo=0,hi=enemies.length; while(lo<hi){const m=(lo+hi)>>1; if(enemies[m].p>=lim) lo=m+1; else hi=m;} return lo; };
    const cntU=(lim)=>{ let lo=0,hi=units.length; while(lo<hi){const m=(lo+hi)>>1; if(units[m].p<=lim) lo=m+1; else hi=m;} return lo; };
    for(const u of units){ u.eng=!!fe&&(u.p-fe.p<=u.rg);
      if(u.eng){ u.cd-=h; if(u.cd<=0){ u.cd+=u.iv; const s=u.s; if(s.aura) continue;
          const dmg=u.d*(nearDrum(u)?1+0.4:1);
          const c=Math.max(1,cntE(u.p-u.rg)); const ti=hash(u.id)%Math.min(c,B.spread);
          let targets=[ti]; if(s.pierce && ti+1<c) targets.push(ti+1);
          if(s.splash){ const tp=enemies[ti].p; targets=[]; for(let j=ti;j>=0&&targets.length<s.maxT&&tp-enemies[j].p<=s.splash;j--) targets.push(j);
            for(let j=ti+1;j<enemies.length&&targets.length<s.maxT&&enemies[j].p>=tp-s.splash;j++) targets.push(j); }
          for(const j of targets){ const e=enemies[j]; e.pend+=Math.max(B.minHit,dmg-e.armor); if(s.slow){e.slowT=s.slowT;e.slow=s.slow;} if(s.poison){e.poT=s.poisonT;e.po=Math.max(e.po,s.poison);} } } }
      else u.cd=Math.max(0,u.cd-h); }
    for(const e of enemies){ e.eng=!!fu&&(fu.p-e.p<=e.rg);
      if(e.eng){ e.cd-=h; if(e.cd<=0){ e.cd+=e.iv; const c=Math.max(1,cntU(e.p+e.rg)); const ti=hash(e.id)%Math.min(c,B.spread);
          if(e.s.splash){ const tp=units[ti].p; let k=0; for(let j=0;j<units.length&&k<e.s.maxT;j++) if(Math.abs(units[j].p-tp)<=e.s.splash){units[j].pend+=e.d;k++;} }
          else units[ti].pend+=e.d; } } else e.cd=Math.max(0,e.cd-h);
      if(e.poT>0){ e.hp-=e.po*h; e.poT-=h; if(e.poT<=0) e.po=0; } else if(e.regen) e.hp=Math.min(e.max,e.hp+e.regen*h);
      if(e.slowT>0) e.slowT-=h; }
    for(const e of enemies){ e.hp-=e.pend; e.pend=0; if(e.hp<=0&&e.s.boss) bossKilled=true; }
    for(const u of units){ u.hp-=u.pend; u.pend=0; if(u.hp<=0) kind[u.t]--; }
    units=units.filter(u=>u.hp>0); enemies=enemies.filter(e=>e.hp>0);
    let fe2=null; for(const e of enemies) if(!fe2||e.p>fe2.p) fe2=e; let fu2=null; for(const u of units) if(!fu2||u.p<fu2.p) fu2=u;
    const nu=[]; for(const u of units){ if(!u.eng) u.p=Math.max(u.p-u.sp*h, fe2?fe2.p:-1e9); if(u.p>0) nu.push(u); else kind[u.t]--; } units=nu;
    const ne=[]; for(const e of enemies){ if(!e.eng){ const sp=e.sp*(e.slowT>0?1-e.slow:1); e.p=Math.min(e.p+sp*h, fu2?fu2.p:1e9);} if(e.p>=B.L) base-=e.base; else ne.push(e);} enemies=ne;
    if(base<=0) return {r:'Fell',time,answers,correct,bossKilled,left:(seq.length-si)+enemies.length,units:units.length,en:enemies.length};
    if(si>=seq.length&&enemies.length===0) return {r:'Cleared',time,answers,correct,base,bossKilled};
  }
  return {r:'Timeout',time,answers,correct};
}
const avail=(lv)=>{const a=[0]; for(let t=1;t<8;t++) if(lv[t-1]>=B.unlock) a.push(t); else break; return a;};
const policies={
  climber:(lv)=>{const a=avail(lv); return a[a.length-1];},
  spreader:(lv)=>{const a=avail(lv); let b=a[a.length-1]; for(const t of a) if(lv[t]<lv[b]) b=t; return b;},
  wordsOnly:(lv)=>{const a=avail(lv).filter(t=>t<3); let b=a[a.length-1]; for(const t of a) if(lv[t]<lv[b]) b=t; return b;},
};
const points=(W,L)=>Math.floor(B.pW*Math.pow(W,B.pExp)+B.pL*L);
const rankCost=(r)=>B.rankCost+B.rankCostStep*r;

function run(pol, acc, ranks, paid, maxWave){
  const lv=[1,0,0,0,0,0,0,0]; const st={k:0,paid}; let W=0, time=0, correct=0, answers=0, fells=0, log=[], timeAtCap=null, waveAtCap=null;
  for(let n=1;n<=maxWave;n++){ let tries=0, r;
    do{ const before=lv.reduce((a,b)=>a+b,0); r=battle(n,lv,ranks,pol,acc,st); tries++; time+=r.time; correct+=r.correct; answers+=r.answers;
        const after=lv.reduce((a,b)=>a+b,0); if(!paid&&timeAtCap===null&&after>=B.cap){ timeAtCap=time; waveAtCap=n; }
        if(r.r!=='Cleared') fells++; }
    while(r.r!=='Cleared'&&tries<6&&!(!paid&&lv.reduce((a,b)=>a+b,0)>=B.cap));
    if(r.r!=='Cleared') break; W=n; log.push(`${n}:${Math.round(r.time)}s${tries>1?'x'+tries:''}`); }
  const L=lv.reduce((a,b)=>a+b,0)-1;
  return {W, time, correct, answers, L, lv:lv.slice(), pts:points(W,L), timeAtCap, waveAtCap, log};
}
function spend(ranks, pts, lv){ const used=[]; for(let t=0;t<8;t++) if(lv[t]>0) used.push(t);
  while(true){ let best=-1; for(const t of used){ if(ranks[t]>=B.maxRank) continue; if(best<0||ranks[t]<ranks[best]) best=t; }
    if(best<0||rankCost(ranks[best])>pts) return pts; pts-=rankCost(ranks[best]); ranks[best]++; } }

const mode=process.argv[2]||'runs';
if(mode==='idle'){ const r=battle(1,[1,0,0,0,0,0,0,0],[0,0,0,0,0,0,0,0],null,0,{k:0}); console.log('idle wave 1:',r.r,r.time.toFixed(0)+'s', 'peak bodies',peak); }
if(mode==='runs'){
  for(const name of (process.argv[3]||'spreader,climber,wordsOnly').split(',')) { const acc=Number(process.argv[4]||0.8);
    const ranks=[0,0,0,0,0,0,0,0]; let bank=0, total=0;
    console.log(`\n== ${name} acc ${acc} ==`);
    for(let i=1;i<=Number(process.argv[5]||4);i++){ peak=0; const r=run(policies[name],acc,ranks,false,80); total+=r.time;
      bank+=r.pts; const before=ranks.join(','); bank=spend(ranks,bank,r.lv);
      console.log(`run ${i}: ranks before [${before}] -> waves ${r.W}, ${(r.time/60).toFixed(1)} min (cap at wave ${r.waveAtCap} after ${r.timeAtCap?(r.timeAtCap/60).toFixed(1):'-'} min), answers ${r.answers}, correct ${r.correct}, levels ${r.lv.join(',')}, points ${r.pts}, peak bodies ${peak}, total ${(total/60).toFixed(0)} min`);
      console.log('   ', r.log.filter((x,j)=>j<3||j%5==4).join(' | ')); }
  } }
if(mode==='wall'){ const lv=JSON.parse(process.argv[3]); const rk=JSON.parse(process.argv[4]); for(let n=Number(process.argv[5]);n<=Number(process.argv[6]);n++){ peak=0; const r=battle(n,lv.slice(),rk,null,0,{k:0,paid:true}); console.log(n,r.r,Math.round(r.time)+'s','left',r.left,'units',r.units,'en',r.en,'peak',peak);} }
if(mode==='paid'){ peak=0; const r=run(policies.spreader,0.8,[0,0,0,0,0,0,0,0],true,Number(process.argv[3]||45));
  console.log(`paid spreader: waves ${r.W}, ${(r.time/60).toFixed(1)} min, correct ${r.correct}, levels ${r.lv.join(',')}, points ${r.pts}, peak ${peak}`); console.log(r.log.filter((x,j)=>j%5==4).join(' | ')); }
