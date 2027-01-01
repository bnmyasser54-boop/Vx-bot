namespace RSBot.WebDashboard
{
    /// <summary>
    /// The HTML dashboard page. Polls /api/status every 2 seconds and
    /// updates the UI without a full reload.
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
  .container { max-width: 900px; margin: 0 auto; }
  header { text-align: center; margin-bottom: 28px; }
  header h1 {
    font-size: 34px; letter-spacing: 3px; color: #d4af37;
    text-shadow: 0 0 18px rgba(212,175,55,.35);
  }
  header p { color: #8a93a6; margin-top: 6px; font-size: 14px; }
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
  .grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(180px, 1fr)); gap: 14px; }
  .stat { background: rgba(255,255,255,.03); border: 1px solid rgba(255,255,255,.07); border-radius: 10px; padding: 14px; }
  .stat .k { font-size: 12px; text-transform: uppercase; letter-spacing: 1px; color: #8a93a6; }
  .stat .v { font-size: 22px; font-weight: 700; color: #f5f0dd; margin-top: 4px; }
  footer { text-align: center; color: #5c6577; font-size: 12px; margin-top: 10px; }
</style>
</head>
<body>
<div class='container'>
  <header>
    <h1>⚔️ VxBot Dashboard</h1>
    <p>Live bot status — updates automatically every 2 seconds</p>
  </header>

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

  <footer>Last update: <span id='ts'>-</span> · VxBot Web Dashboard</footer>
</div>

<script>
function fmt(n){ return Number(n).toLocaleString('en-US'); }
function pct(v, m){ return m > 0 ? Math.max(0, Math.min(100, (v / m) * 100)) : 0; }
async function refresh(){
  try {
    const r = await fetch('/api/status');
    const s = await r.json();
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
  } catch(e) { /* server unreachable */ }
}
refresh();
setInterval(refresh, 2000);
</script>
</body>
</html>
";
    }
}
