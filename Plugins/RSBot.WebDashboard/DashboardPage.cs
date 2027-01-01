namespace RSBot.WebDashboard
{
    /// <summary>
    /// The HTML dashboard page. Polls the JSON APIs every 2 seconds and
    /// updates the UI without a full reload. Sections: Overview, Character,
    /// Inventory, Skills, Party.
    /// </summary>
    internal static class DashboardPage
    {
        public const string Html = @"
<!DOCTYPE html>
<html lang='en'>
<head>
<meta charset='utf-8'>
<meta name='viewport' content='width=device-width, initial-scale=1'>
<title>VxBot Dashboard</title>
<style>
  * { box-sizing: border-box; margin: 0; padding: 0; }
  body {
    font-family: 'Segoe UI', Tahoma, sans-serif;
    background: radial-gradient(ellipse at top, #1a2233 0%, #0b0f17 70%);
    color: #e8e6df;
    min-height: 100vh;
    padding: 24px;
  }
  .container { max-width: 960px; margin: 0 auto; }
  header { text-align: center; margin-bottom: 22px; }
  header h1 {
    font-size: 34px; letter-spacing: 3px; color: #d4af37;
    text-shadow: 0 0 18px rgba(212,175,55,.35);
  }
  header p { color: #8a93a6; margin-top: 6px; font-size: 14px; }
  .tabs { display: flex; gap: 8px; flex-wrap: wrap; margin-bottom: 18px; }
  .tab {
    padding: 9px 18px; border-radius: 9px; cursor: pointer;
    background: rgba(255,255,255,.05); border: 1px solid rgba(212,175,55,.25);
    color: #cfd6e4; font-size: 14px; transition: all .2s;
  }
  .tab:hover { background: rgba(212,175,55,.12); }
  .tab.active { background: rgba(212,175,55,.2); color: #f5f0dd; border-color: #d4af37; }
  .section { display: none; }
  .section.active { display: block; }
  .card {
    background: rgba(255,255,255,.04);
    border: 1px solid rgba(212,175,55,.25);
    border-radius: 14px;
    padding: 22px;
    margin-bottom: 18px;
    box-shadow: 0 8px 30px rgba(0,0,0,.45);
  }
  .char-head { display: flex; justify-content: space-between; align-items: center; flex-wrap: wrap; gap: 10px; }
  .char-name { font-size: 26px; font-weight: 700; color: #f5f0dd; }
  .char-level { font-size: 15px; color: #d4af37; }
  .status { display: inline-flex; align-items: center; gap: 8px; font-size: 14px; }
  .dot { width: 12px; height: 12px; border-radius: 50%; background: #666; }
  .dot.on { background: #3ddc84; box-shadow: 0 0 10px #3ddc84; }
  .dot.off { background: #e05252; box-shadow: 0 0 10px #e05252; }
  .bar-row { margin-top: 16px; }
  .bar-label { display: flex; justify-content: space-between; font-size: 13px; color: #aab3c5; margin-bottom: 5px; }
  .bar { height: 16px; background: #141a26; border-radius: 8px; overflow: hidden; border: 1px solid rgba(255,255,255,.08); }
  .bar > div { height: 100%; width: 0%; transition: width .6s ease; }
  .hp > div { background: linear-gradient(90deg, #c0392b, #e74c3c); }
  .mp > div { background: linear-gradient(90deg, #2471a3, #3498db); }
  .grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(170px, 1fr)); gap: 14px; }
  .stat { background: rgba(255,255,255,.03); border: 1px solid rgba(255,255,255,.07); border-radius: 10px; padding: 14px; }
  .stat .k { font-size: 12px; text-transform: uppercase; letter-spacing: 1px; color: #8a93a6; }
  .stat .v { font-size: 21px; font-weight: 700; color: #f5f0dd; margin-top: 4px; }
  table { width: 100%; border-collapse: collapse; font-size: 14px; }
  th, td { padding: 8px 10px; text-align: left; border-bottom: 1px solid rgba(255,255,255,.07); }
  th { color: #d4af37; font-size: 12px; text-transform: uppercase; letter-spacing: 1px; }
  tr:hover td { background: rgba(255,255,255,.03); }
  .empty { color: #8a93a6; text-align: center; padding: 24px; font-size: 14px; }
  .leader { color: #d4af37; font-weight: 700; }
  footer { text-align: center; color: #5c6577; font-size: 12px; margin-top: 10px; }
</style>
</head>
<body>
<div class='container'>
  <header>
    <h1>⚔️ VxBot Dashboard</h1>
    <p>Live bot data — updates automatically every 2 seconds</p>
  </header>

  <div class='tabs'>
    <div class='tab active' data-tab='overview'>Overview</div>
    <div class='tab' data-tab='character'>Character</div>
    <div class='tab' data-tab='inventory'>Inventory</div>
    <div class='tab' data-tab='skills'>Skills</div>
    <div class='tab' data-tab='party'>Party</div>
  </div>

  <!-- OVERVIEW -->
  <div class='section active' id='sec-overview'>
    <div class='card'>
      <div class='char-head'>
        <div>
          <div class='char-name' id='name'>-</div>
          <div class='char-level' id='level'>Level -</div>
        </div>
        <div class='status'><span class='dot' id='dot'></span><span id='botStatus'>-</span></div>
      </div>
      <div class='bar-row'>
        <div class='bar-label'><span>HP</span><span id='hpText'>-</span></div>
        <div class='bar hp'><div id='hpBar'></div></div>
      </div>
      <div class='bar-row'>
        <div class='bar-label'><span>MP</span><span id='mpText'>-</span></div>
        <div class='bar mp'><div id='mpBar'></div></div>
      </div>
    </div>
    <div class='card'>
      <div class='grid'>
        <div class='stat'><div class='k'>Gold</div><div class='v' id='gold'>-</div></div>
        <div class='stat'><div class='k'>Experience</div><div class='v' id='xp'>-</div></div>
        <div class='stat'><div class='k'>Region</div><div class='v' id='region'>-</div></div>
        <div class='stat'><div class='k'>Position</div><div class='v' id='pos'>-</div></div>
      </div>
    </div>
  </div>

  <!-- CHARACTER -->
  <div class='section' id='sec-character'>
    <div class='card'>
      <div class='grid' id='charGrid'></div>
    </div>
  </div>

  <!-- INVENTORY -->
  <div class='section' id='sec-inventory'>
    <div class='card'>
      <h3 style='color:#d4af37;margin-bottom:12px'>Equipped</h3>
      <div id='equippedList'></div>
    </div>
    <div class='card'>
      <h3 style='color:#d4af37;margin-bottom:12px'>Inventory <span id='freeSlots' style='color:#8a93a6;font-size:13px'></span></h3>
      <div id='invList'></div>
    </div>
  </div>

  <!-- SKILLS -->
  <div class='section' id='sec-skills'>
    <div class='card'>
      <h3 style='color:#d4af37;margin-bottom:12px'>Masteries</h3>
      <div id='masteryList'></div>
    </div>
    <div class='card'>
      <h3 style='color:#d4af37;margin-bottom:12px'>Known Skills</h3>
      <div id='skillList'></div>
    </div>
  </div>

  <!-- PARTY -->
  <div class='section' id='sec-party'>
    <div class='card'>
      <h3 style='color:#d4af37;margin-bottom:12px'>Party Members</h3>
      <div id='partyList'></div>
    </div>
  </div>

  <footer>Last update: <span id='ts'>-</span> · VxBot Web Dashboard</footer>
</div>

<script>
function fmt(n){ return Number(n).toLocaleString('en-US'); }
function pct(v, m){ return m > 0 ? Math.max(0, Math.min(100, (v / m) * 100)) : 0; }
function esc(s){ return String(s == null ? '-' : s).replace(/[&<>'"]/g, c => ({'&':'&amp;','<':'&lt;','>':'&gt;',"'":'&#39;','"':'&quot;'}[c])); }
function table(rows, headers){
  if(!rows.length) return '<div class=''empty''>Nothing here yet.</div>';
  let h = '<table><tr>' + headers.map(x => '<th>' + x + '</th>').join('') + '</tr>';
  rows.forEach(r => { h += '<tr>' + r.map(c => '<td>' + c + '</td>').join('') + '</tr>'; });
  return h + '</table>';
}

// Tabs
document.querySelectorAll('.tab').forEach(t => {
  t.addEventListener('click', () => {
    document.querySelectorAll('.tab').forEach(x => x.classList.remove('active'));
    document.querySelectorAll('.section').forEach(x => x.classList.remove('active'));
    t.classList.add('active');
    document.getElementById('sec-' + t.dataset.tab).classList.add('active');
  });
});

async function refreshStatus(){
  try {
    const s = await (await fetch('/api/status')).json();
    document.getElementById('name').textContent = s.name;
    document.getElementById('level').textContent = 'Level ' + s.level;
    document.getElementById('hpText').textContent = fmt(s.hp) + ' / ' + fmt(s.maxHp);
    document.getElementById('mpText').textContent = fmt(s.mp) + ' / ' + fmt(s.maxMp);
    document.getElementById('hpBar').style.width = pct(s.hp, s.maxHp) + '%';
    document.getElementById('mpBar').style.width = pct(s.mp, s.maxMp) + '%';
    document.getElementById('gold').textContent = fmt(s.gold);
    document.getElementById('xp').textContent = fmt(s.experience);
    document.getElementById('region').textContent = s.regionX + ', ' + s.regionY;
    document.getElementById('pos').textContent = s.posX + ', ' + s.posY;
    const dot = document.getElementById('dot');
    dot.className = 'dot ' + (s.botRunning ? 'on' : 'off');
    document.getElementById('botStatus').textContent =
      !s.inGame ? 'Not in game' : (s.botRunning ? 'Bot running' : 'Bot stopped');
    document.getElementById('ts').textContent = s.timestamp;
  } catch(e) {}
}

async function refreshCharacter(){
  try {
    const c = await (await fetch('/api/character')).json();
    if(!c.inGame){ document.getElementById('charGrid').innerHTML = '<div class=''empty''>Not in game.</div>'; return; }
    const stats = [
      ['Level', c.level + ' / ' + c.maxLevel],
      ['Strength', c.strength],
      ['Stat Points', c.statPoints],
      ['Skill Points', fmt(c.skillPoints)],
      ['Skill XP', fmt(c.skillExperience)],
      ['Berserk Level', c.berzerkLevel],
      ['Gold', fmt(c.gold)],
      ['Experience', fmt(c.experience)],
      ['World', c.worldId],
      ['Region', c.regionX + ', ' + c.regionY],
      ['Position', c.posX + ', ' + c.posY],
    ];
    document.getElementById('charGrid').innerHTML =
      stats.map(([k,v]) => '<div class=''stat''><div class=''k''>' + k + '</div><div class=''v''>' + v + '</div></div>').join('');
  } catch(e) {}
}

async function refreshInventory(){
  try {
    const d = await (await fetch('/api/inventory')).json();
    if(!d.inGame){ document.getElementById('invList').innerHTML = '<div class=''empty''>Not in game.</div>'; return; }
    document.getElementById('freeSlots').textContent = '(' + d.freeSlots + ' free slots)';
    document.getElementById('equippedList').innerHTML = table(
      (d.equipped || []).map(i => [esc(i.name), '+' + i.optLevel, fmt(i.durability)]),
      ['Item', 'Enhancement', 'Durability']);
    document.getElementById('invList').innerHTML = table(
      (d.items || []).map(i => [esc(i.name), i.amount, '+' + i.optLevel, fmt(i.durability)]),
      ['Item', 'Amount', 'Enhancement', 'Durability']);
  } catch(e) {}
}

async function refreshSkills(){
  try {
    const d = await (await fetch('/api/skills')).json();
    if(!d.inGame){ document.getElementById('skillList').innerHTML = '<div class=''empty''>Not in game.</div>'; return; }
    document.getElementById('masteryList').innerHTML = table(
      (d.masteries || []).map(m => [esc(m.name), m.level]),
      ['Mastery', 'Level']);
    document.getElementById('skillList').innerHTML = table(
      (d.skills || []).map(s => [esc(s.name), s.enabled ? 'Enabled' : 'Disabled']),
      ['Skill', 'Status']);
  } catch(e) {}
}

async function refreshParty(){
  try {
    const d = await (await fetch('/api/party')).json();
    if(!d.inParty){ document.getElementById('partyList').innerHTML = '<div class=''empty''>Not in a party.</div>'; return; }
    document.getElementById('partyList').innerHTML = table(
      (d.members || []).map(m => [
        (m.isLeader ? '<span class=''leader''>★ </span>' : '') + esc(m.name),
        m.level, esc(m.guild), m.healthMana + '%']),
      ['Member', 'Level', 'Guild', 'HP/MP']);
  } catch(e) {}
}

function refreshAll(){ refreshStatus(); refreshCharacter(); refreshInventory(); refreshSkills(); refreshParty(); }
refreshAll();
setInterval(refreshAll, 2000);
</script>
</body>
</html>
";
    }
}
