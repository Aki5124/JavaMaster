const $=s=>document.querySelector(s),$$=s=>[...document.querySelectorAll(s)];
function toast(t){const e=$("#toast");e.textContent=t;e.classList.add("on");clearTimeout(toast.t);toast.t=setTimeout(()=>e.classList.remove("on"),2400)}

/* ---------- sample data (replace with API calls later) ---------- */
const names=["Aira Mendoza","Joshua Dela Cruz","Maria Santos","Carlo Reyes","Bianca Lim","Paolo Garcia","Kyla Ramos","Miguel Torres","Janelle Cruz","Renz Villanueva","Trisha Navarro","Gab Aquino"];
const quizzes=[];   // quizzes live on live-quizzes.html for now

/* ---------- routing ---------- */
const views=["home","classes","detail","reports"];const nv={home:"home",classes:"classes",detail:"classes",reports:"reports"};
function route(){
  const h=location.hash.slice(1),v=views.includes(h)?h:"home";
  views.forEach(n=>$("#v-"+n).hidden=n!==v);
  $$(".nav-item[data-v]").forEach(a=>a.classList.toggle("active",a.dataset.v===nv[v]));
  $("#pop").hidden=true;
  if(v==="classes")drawClasses();
  if(v==="detail")drawDetail();
  if(v==="reports")initReports();
}
addEventListener("hashchange",route);
$("#bell").onclick=()=>$("#pop").hidden=!$("#pop").hidden;
$$(".nav-item[data-soon]").forEach(a=>a.onclick=e=>{e.preventDefault();toast(a.dataset.soon+" isn't designed yet.")});

/* ---------- sections (the teacher sets these after a quiz) ---------- */
const sections=["BSIT 2-1","BSIT 2-2","BSIT 2-3"];
const roster=names.map((n,i)=>({n,sec:i<6?sections[0]:i<9?sections[1]:""}));
const OFF=[12,-6,4,14,-10,8,-14,2,6,-4,10,-22],seedOf=s=>[...s].reduce((a,c)=>a+c.charCodeAt(0),0);
const scoreOf=(i,q)=>{const d=seedOf(q);return Math.min(100,76+(q?d%7-3:0)+OFF[(i+d)%12])};
const status=a=>a>=75?["fin","On track"]:a>=60?["sch","Needs review"]:["bad","At risk"];
const members=k=>roster.map((r,i)=>({...r,i,avg:scoreOf(i,"")})).filter(r=>r.sec===k);
const mean=a=>Math.round(a.reduce((x,y)=>x+y,0)/a.length);
let cur="";
function drawClasses(){
  $("#cg").innerHTML=[["","No section yet"],...sections.map(x=>[x,x])].filter(([k])=>k||members("").length).map(([k,l])=>{
    const m=members(k);
    return `<button class="cc" data-k="${k}"><h2>${l}</h2><p>${m.length?m.length+" students":"No students yet"}</p>${m.length?`<div class="row" style="margin-top:14px"><span style="color:var(--muted)">Average score</span><b>${mean(m.map(x=>x.avg))}%</b></div><div class="bar" style="margin:8px 0 0"><i style="width:${mean(m.map(x=>x.avg))}%"></i></div>`:""}</button>`}).join("");
  $$("#cg .cc").forEach(b=>b.onclick=()=>{cur=b.dataset.k;location.hash="detail"});
  const u=members("");$("#np").hidden=!u.length;
  $("#np").innerHTML=u.length?`<h2>No section yet</h2><p style="color:var(--muted);margin:-8px 0 12px">${u.length} students. Change a student’s section from Reports.</p><div class="tw"><table><thead><tr><th>Student</th><th>Average score</th><th>Status</th></tr></thead><tbody>${u.map(x=>{const t=status(x.avg);return `<tr><td><b>${x.n}</b></td><td>${x.avg}%</td><td><span class="chip ${t[0]}">${t[1]}</span></td></tr>`}).join("")}</tbody></table></div>`:"";
}
$("#newc").onclick=()=>{$("#kn").value="";$("#dk").showModal();$("#kn").focus()};
$("#kx").onclick=()=>$("#dk").close();
$("#ks").onclick=()=>{const n=$("#kn").value.trim();if(!n){$("#kn").focus();toast("Add a section name first.");return}
  if(!sections.includes(n))sections.push(n);$("#dk").close();drawClasses();toast("Section created.")};
function drawDetail(){
  const m=members(cur);$("#dn").textContent=cur||"No section yet";
  $("#ds").textContent=`${m.length} students. Change a student's section from Reports.`;
  $("#db").innerHTML=m.length?`<table><thead><tr><th>Student</th><th>Average score</th><th>Status</th></tr></thead><tbody>${m.map(x=>{const t=status(x.avg);return `<tr><td><b>${x.n}</b></td><td>${x.avg}%</td><td><span class="chip ${t[0]}">${t[1]}</span></td></tr>`}).join("")}</tbody></table>`:`<p class="empty">No students here yet. Place students in this section from Reports.</p>`;
}

/* ---------- reports ---------- */
const miss=[["What does int x = 5 / 2; store in x?",58],["What is the value of 10 % 3?",44],["Which data type holds only true or false?",31],["What does System.out.println do?",27]];
let rows=[];
function initReports(){
  const v=$("#rc").value||"*";
  $("#rc").innerHTML='<option value="*">All sections</option><option value="">No section yet</option>'+sections.map(x=>`<option>${x}</option>`).join("");$("#rc").value=v;
  if(!$("#rq").options.length){
    $("#rq").innerHTML='<option value="">All quizzes</option>'+[...new Set(quizzes.filter(x=>x.s==="fin"||x.s==="live").map(x=>x.t))].map(t=>`<option>${t}</option>`).join("");
    $("#rc").onchange=$("#rq").onchange=drawReports;
  }
  drawReports();
}
function drawReports(){
  const k=$("#rc").value,q=$("#rq").value,sd=seedOf(q);
  rows=roster.map((r,i)=>({...r,i,avg:scoreOf(i,q),taken:3+(i+sd)%5})).filter(r=>k==="*"||r.sec===k).sort((a,b)=>a.avg-b.avg);
  const av=rows.map(r=>r.avg),has=av.length,none=roster.filter(r=>!r.sec).length;
  $("#rb").hidden=!none;$("#rbt").textContent=`${none} student${none>1?"s have":" has"} no section yet.`;
  $("#rbs").innerHTML=sections.map(x=>`<option>${x}</option>`).join("");
  $("#rs").innerHTML=[[has?mean(av)+"%":"-","Average score"],[has?Math.max(...av)+"%":"-","Highest score"],[has?Math.min(...av)+"%":"-","Lowest score"],[(100-sd%12)+"%","Finished the quiz"]].map(([b,l])=>`<div><b>${b}</b><span>${l}</span></div>`).join("");
  const bk=[["0-59",0,59],["60-69",60,69],["70-79",70,79],["80-89",80,89],["90-100",90,100]].map(([l,a,z])=>[l,av.filter(x=>x>=a&&x<=z).length]);
  const mx=Math.max(1,...bk.map(b=>b[1]));
  $("#rh").innerHTML=bk.map(([l,n])=>`<div><b>${n}</b><i style="height:${n/mx*75}%"></i><small>${l}</small></div>`).join("");
  $("#rm").innerHTML=miss.map(m=>[m[0],Math.max(5,m[1]+sd%9-4)]).sort((a,b)=>b[1]-a[1]).slice(0,3).map(m=>`<li>${m[0]}<br><span>${m[1]}% of students missed this</span></li>`).join("");
  $("#rr").innerHTML=has?rows.map(r=>{const t=status(r.avg);return `<tr><td><b>${r.n}</b></td><td><select data-i="${r.i}" aria-label="Section for ${r.n}"><option value="">Not set</option>${sections.map(x=>`<option${x===r.sec?" selected":""}>${x}</option>`).join("")}</select></td><td>${r.avg}%</td><td><span class="chip ${t[0]}">${t[1]}</span></td></tr>`}).join(""):`<tr><td colspan="4" class="empty">No students match this filter.</td></tr>`;
  $$("#rr select").forEach(e=>e.onchange=()=>{roster[+e.dataset.i].sec=e.value;drawReports();toast("Section saved.")});
}
$("#rba").onclick=()=>{const v=$("#rbs").value;roster.forEach(r=>{if(!r.sec)r.sec=v});drawReports();toast("Sections saved.")};
$("#exp").onclick=()=>{
  const csv="Student,Section,Score,Status\n"+rows.map(r=>[r.n,r.sec||"Not set",r.avg,status(r.avg)[1]].join(",")).join("\n");
  const a=document.createElement("a");a.href=URL.createObjectURL(new Blob([csv],{type:"text/csv"}));
  a.download="java-master-results.csv";a.click();toast("CSV exported.");
};

/* ---------- profile dropdown ---------- */
const pb=$("#profileButton"),dm=$("#dropdownMenu");
pb.onclick=e=>{e.stopPropagation();pb.setAttribute("aria-expanded",dm.classList.toggle("open"))};
document.addEventListener("click",e=>{if(!dm.contains(e.target)){dm.classList.remove("open");pb.setAttribute("aria-expanded","false")}});
addEventListener("keydown",e=>{if(e.key==="Escape"){dm.classList.remove("open");$("#pop").hidden=true}});

/* ---------- Home greeting (typed letter by letter) ---------- */
var TYPING_DELAY = 400, TYPING_SPEED = 40, typingTimer = null;

function setGreeting(message) {
  var name = localStorage.getItem('loggedInUsername') || 'User01';
  var text = message.replace('{user}', '@' + name);
  var el = document.getElementById('greetingText');
  clearTimeout(typingTimer);
  el.setAttribute('aria-label', text);
  el.textContent = '';
  var letters = [];
  text.split('').forEach(function (ch) {
    var span = document.createElement('span');
    span.className = 'greeting-char';
    span.setAttribute('aria-hidden', 'true');
    span.textContent = ch;
    el.appendChild(span);
    letters.push(span);
  });
  drawBubble();
  if (window.matchMedia('(prefers-reduced-motion: reduce)').matches) {
    letters.forEach(function (s) { s.classList.add('shown'); });
    return;
  }
  var i = 0;
  function typeNext() {
    if (i > 0) letters[i - 1].classList.remove('cursor');
    if (i >= letters.length) return;
    letters[i].classList.add('shown', 'cursor');
    i++;
    if (i === letters.length) {
      typingTimer = setTimeout(function () { letters[i - 1].classList.remove('cursor'); }, 1500);
    } else {
      typingTimer = setTimeout(typeNext, TYPING_SPEED);
    }
  }
  typingTimer = setTimeout(typeNext, TYPING_DELAY);
}

function drawBubble() {
  var bubble = document.getElementById('speechBubble');
  var svg = document.getElementById('bubbleShape');
  var path = document.getElementById('bubblePath');
  var k = window.innerWidth / 1920;
  var w = bubble.offsetWidth, h = bubble.offsetHeight;
  var hs = 2 * k, r = 28 * k;
  var d = [
    'M', r + hs, hs,
    'H', w - r - hs,
    'A', r, r, 0, 0, 1, w - hs, r + hs,
    'V', h - r - hs,
    'A', r, r, 0, 0, 1, w - r - hs, h - hs,
    'H', 44 * k,
    'Q', 22 * k, h - hs + 2 * k, -7 * k, h + 4 * k,
    'Q', -1 * k, h - 9 * k, hs, h - 25 * k,
    'V', r + hs,
    'A', r, r, 0, 0, 1, r + hs, hs,
    'Z'
  ].join(' ');
  path.setAttribute('d', d);
  path.setAttribute('stroke-width', 4 * k);
  svg.setAttribute('width', w + 12 * k);
  svg.setAttribute('height', h + 9 * k);
  svg.setAttribute('viewBox', [-12 * k, 0, w + 12 * k, h + 9 * k].join(' '));
}

var hr = new Date().getHours();
setGreeting('Good ' + (hr < 12 ? 'morning' : hr < 18 ? 'afternoon' : 'evening') + ', Prof. {user}!');
new ResizeObserver(drawBubble).observe(document.getElementById('speechBubble'));
if (document.fonts) document.fonts.ready.then(drawBubble);

route();