// The phone page's HTML. Copyright (C) Arikawashi. GPL-3.0.
namespace WaggleHub.Services {
    static class RemotePage {
        public const string Html = @"<!DOCTYPE html><html lang=""en""><head><meta charset=""utf-8""><meta name=""viewport"" content=""width=device-width,initial-scale=1"">
<title>Waggle Hub</title>
<style>
:root{color-scheme:dark}body{margin:0;font:15px/1.4 system-ui,Segoe UI,sans-serif;background:#16131c;color:#ece8f2}
main{max-width:640px;margin:0 auto;padding:16px}h1{font-size:18px;margin:0 0 12px}
.card{background:#211d29;border:1px solid #332d3d;border-radius:10px;padding:14px;margin-bottom:12px}
.row{display:flex;justify-content:space-between;padding:4px 0}.muted{color:#a69fb3}.big{font-size:22px;font-weight:600}
button{font:inherit;border:0;border-radius:8px;padding:12px 0;flex:1;background:#332d3d;color:#ece8f2}button.go{background:#f2b53a;color:#1a1408;font-weight:600}
.btns{display:flex;gap:8px}img{width:100%;border-radius:8px;display:block;background:#0e0c12;min-height:60px}
input{font:inherit;padding:10px;border-radius:8px;border:1px solid #332d3d;background:#16131c;color:inherit;width:9em;letter-spacing:.2em}
#err{color:#f08a8a;min-height:1.4em}
</style></head><body><main>
<h1>Waggle Hub</h1>
<div class=""card"" id=""login""><div class=""muted"">PIN from Waggle Hub (Tools page)</div><p><input id=""pin"" inputmode=""numeric"" maxlength=""6"" autocomplete=""off""> <button class=""go"" style=""padding:10px 18px;flex:none"" onclick=""savePin()"">Open</button></p></div>
<div id=""app"" hidden>
<div class=""card""><div class=""big"" id=""state"">...</div><div class=""muted"" id=""task""></div></div>
<div class=""card""><div class=""row""><span class=""muted"">Honey per hour</span><b id=""hph"">-</b></div><div class=""row""><span class=""muted"">Honey this run</span><b id=""hrun"">-</b></div><div class=""row""><span class=""muted"">Running for</span><b id=""run"">-</b></div><div class=""row""><span class=""muted"">Updated</span><span id=""time"" class=""muted"">-</span></div></div>
<div class=""card btns""><button class=""go"" onclick=""cmd('start')"">Start</button><button onclick=""cmd('pause')"">Pause</button><button onclick=""cmd('stop')"">Stop</button></div>
<div class=""card""><img id=""shot"" alt=""Game picture""><div class=""muted"" style=""margin-top:6px"">Game picture, every 10 seconds</div></div>
</div><div id=""err""></div></main>
<script>
let pin=localStorage.getItem('wagglePin')||'';
const $=id=>document.getElementById(id);
function fmt(n){if(!n)return '0';const u=['','K','M','B','T','Q'];let i=0;while(n>=1000&&i<u.length-1){n/=1000;i++}return (n<10&&i?n.toFixed(2):n<100&&i?n.toFixed(1):Math.round(n))+u[i]}
function savePin(){pin=$('pin').value.trim();localStorage.setItem('wagglePin',pin);start()}
async function api(p,opt){const r=await fetch(p,Object.assign({headers:{'X-Pin':pin},cache:'no-store'},opt||{}));if(r.status==401){$('login').hidden=false;$('app').hidden=true;throw new Error('Wrong PIN')}if(r.status==429){throw new Error('Too many wrong PINs. Wait 10 minutes.')}return r}
async function status(){try{const s=await (await api('/api/status')).json();$('login').hidden=true;$('app').hidden=false;$('err').textContent='';
$('state').textContent=s.state=='Stopped'?'Ready':s.state=='Not open'?'Engine off':s.state;$('task').textContent=s.task||'';$('hph').textContent=fmt(s.honeyHour);$('hrun').textContent=fmt(s.honeyRun);
$('run').textContent=s.running?Math.floor(s.running/60)+'h '+(s.running%60)+'m':'-';$('time').textContent=s.time}catch(e){$('err').textContent=e.message}}
async function shot(){try{const r=await api('/api/shot');if(r.ok){const u=URL.createObjectURL(await r.blob());const o=$('shot').src;$('shot').src=u;if(o)URL.revokeObjectURL(o)}}catch(e){}}
async function cmd(c){if(c=='stop'&&!confirm('Stop the macro?'))return;try{await api('/api/cmd?c='+c,{method:'POST'});setTimeout(status,1500)}catch(e){$('err').textContent=e.message}}
let started=false;function start(){status();shot();if(!started){started=true;setInterval(status,5000);setInterval(shot,10000)}}
if(pin)start();
</script></body></html>";
    }
}
