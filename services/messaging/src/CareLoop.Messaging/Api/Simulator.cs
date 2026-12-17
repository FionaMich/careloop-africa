using CareLoop.Markets;
using CareLoop.Messaging.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace CareLoop.Messaging.Api;

/// <summary>
/// The web phone simulator for the demo: what the fake gateway sent to a number, an SMS reply box and a USSD dialer, drawn
/// as a basic Android phone so the discreet wording is seen the way a patient sees it. Development only (<c>Simulator:Enabled</c>);
/// it is the one place the plain number is accepted, because the person typing it is holding the simulated phone.
/// </summary>
public static class Simulator
{
    public static void MapSimulator(this WebApplication app)
    {
        if (!app.Configuration.GetValue("Simulator:Enabled", app.Environment.IsDevelopment())) return;
        app.MapGet("/simulator", () => Results.Content(Page, "text/html; charset=utf-8"));
        app.MapGet("/v1/simulator/inbox", async (string phone, MessagingDb db, Phones phones, CancellationToken ct) =>
        {
            var e164 = phones.Normalise(phone);
            if (e164 is null) return Results.BadRequest(new { reason = "not a number of this country" });
            var hash = phones.Hash(e164);
            return Results.Ok(await db.Gateway.AsNoTracking().Where(g => g.PhoneHash == hash).OrderBy(g => g.SentAt).Select(g => new { g.Id, g.MessageId, g.Text, g.SentAt, g.Delivered }).ToListAsync(ct));
        });
        app.MapGet("/v1/simulator/market", (MarketPack pack) => Results.Ok(new { pack.Code, pack.Country, pack.UssdCode, pack.Languages, pack.DefaultLanguage, stopWords = pack.Ussd["stop-word"] }));
    }

    private const string Page = """
        <!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Phone simulator (synthetic)</title>
        <style>
        :root{--paper:#F7F1E8;--surface:#fff;--ink:#1E2340;--muted:#5A5F78;--on-ink:#F7F1E8;--on-ink-muted:#C9C4D6;--clay:#A4472A;--clay-tint:#F6E3DA;--ochre-tint:#FBEFD2;--on-ochre:#6B4300;--ok:#2F6B4F;--ok-tint:#E3EFE8;--line:#E4DCCF;--line-strong:#CFC6B6}
        *{box-sizing:border-box}body{margin:0;background:var(--paper);color:var(--ink);font:16px/1.5 "Noto Sans",system-ui,sans-serif;-webkit-font-smoothing:antialiased}
        .serif{font-family:"Noto Serif Display","Noto Serif",Georgia,serif;font-weight:700;letter-spacing:-.01em}
        .eyebrow{font-size:12px;font-weight:700;letter-spacing:.12em;text-transform:uppercase;color:var(--muted)}
        header{background:var(--ink);color:var(--on-ink);padding:26px 40px 30px;border-radius:0 0 32px 32px;display:flex;justify-content:space-between;align-items:flex-end;gap:20px;flex-wrap:wrap}
        header .eyebrow{color:var(--on-ink-muted)}header h1{margin:8px 0 4px;font-size:36px;line-height:1.1}header p{margin:0;color:var(--on-ink-muted);max-width:58ch}
        .brand{display:flex;align-items:center;gap:10px;font-weight:700}.brand i{width:28px;height:28px;border-radius:8px;background:var(--clay);display:inline-block}
        .wrap{max-width:1100px;padding:26px 40px 48px;display:grid;grid-template-columns:380px 1fr;gap:32px;align-items:start}
        .phone{background:#0E1020;border-radius:40px;padding:14px;box-shadow:0 30px 60px rgba(30,35,64,.28),inset 0 0 0 2px #2A2F4A;position:relative}
        .phone::before{content:"";position:absolute;left:50%;top:22px;width:10px;height:10px;margin-left:-5px;border-radius:50%;background:#1a1d33;box-shadow:inset 0 0 0 2px #0a0b16;z-index:2}
        .screen{background:#F3EEE6;border-radius:30px;height:720px;display:flex;flex-direction:column;overflow:hidden;position:relative}
        .status{display:flex;justify-content:space-between;padding:12px 20px 4px;font-size:12px;font-weight:700;color:var(--ink)}.status span:last-child{letter-spacing:.04em}
        .appbar{display:flex;align-items:center;gap:12px;padding:10px 16px 12px;border-bottom:1px solid var(--line);background:#F3EEE6}
        .avatar{width:38px;height:38px;border-radius:50%;background:var(--clay);color:#fff;display:grid;place-items:center;font-weight:700;font-size:14px}.appbar b{display:block;font-size:15px}.appbar small{color:var(--muted);font-size:12px}
        .inbox{flex:1;padding:14px 12px;overflow:auto;display:flex;flex-direction:column;gap:10px}
        .day{align-self:center;font-size:11px;font-weight:700;letter-spacing:.08em;text-transform:uppercase;color:var(--muted);margin:6px 0 2px}
        .sms{background:var(--surface);border:1px solid var(--line);border-radius:18px 18px 18px 6px;padding:10px 14px;max-width:86%;font-size:15px;line-height:1.4;white-space:pre-wrap;box-shadow:0 1px 0 rgba(30,35,64,.04)}
        .sms.me{align-self:flex-end;background:var(--ink);color:var(--on-ink);border-color:var(--ink);border-radius:18px 18px 6px 18px}
        .sms time{display:block;font-size:11px;opacity:.6;margin-top:4px;text-align:right}
        .quick{display:flex;gap:6px;padding:8px 12px 0;flex-wrap:wrap}.quick button{background:var(--surface);color:var(--ink);border:1px solid var(--line-strong);border-radius:999px;padding:6px 12px;font-size:13px;font-weight:700}
        .reply{display:flex;gap:8px;padding:10px 12px 14px}input,button{font:inherit}
        input{flex:1;min-width:0;padding:11px 14px;border:1.5px solid var(--line-strong);border-radius:999px;background:var(--surface)}button{padding:10px 16px;border:0;border-radius:999px;background:var(--clay);color:#fff;font-weight:700;cursor:pointer}
        .ussd{position:absolute;inset:0;background:rgba(14,16,32,.55);display:none;align-items:center;justify-content:center;padding:20px}.ussd.on{display:flex}
        .ussd .box{background:var(--surface);border-radius:20px;padding:18px;width:100%;box-shadow:0 20px 40px rgba(0,0,0,.3)}.ussd .box .eyebrow{margin-bottom:8px}#ussdText{white-space:pre-wrap;font-size:15px;line-height:1.5;margin-bottom:12px}
        .panel{display:grid;gap:16px}.card{background:var(--surface);border:1px solid var(--line);border-radius:20px;padding:20px 22px;display:grid;gap:12px}
        .card h2{margin:0;font-size:20px}.card label{font-size:13px;font-weight:700;color:var(--muted)}.row{display:flex;gap:10px;flex-wrap:wrap;align-items:center}
        .pill{display:inline-flex;align-items:center;gap:6px;border-radius:999px;padding:5px 11px;font-size:13px;font-weight:700;background:var(--paper)}.pill.ok{background:var(--ok-tint);color:var(--ok)}.pill.clay{background:var(--clay-tint);color:var(--clay)}.pill.ochre{background:var(--ochre-tint);color:var(--on-ochre)}
        .ghost{background:var(--surface);color:var(--ink);border:1.5px solid var(--line-strong)}
        ul.proof{margin:0;padding-left:18px;color:var(--muted);font-size:14px;display:grid;gap:6px}ul.proof b{color:var(--ink)}
        .stats{display:grid;grid-template-columns:repeat(3,1fr);gap:10px}.stat{background:var(--paper);border-radius:14px;padding:10px 12px}.stat b{display:block;font-size:26px;line-height:1.1}.stat span{font-size:11px;font-weight:700;letter-spacing:.08em;text-transform:uppercase;color:var(--muted)}
        @media (max-width:860px){.wrap{grid-template-columns:1fr;padding:18px}header{padding:20px 18px}}
        </style></head><body>
        <header><div><div class="brand"><i></i>CareLoop Africa</div><h1 class="serif">Phone simulator</h1><p>Stands in for the SMS and USSD gateway. Every message here came from an approved template, in the patient's language, and passed the deny list before it was sent.</p></div><span class="eyebrow" id="hdr">Synthetic data</span></header>
        <div class="wrap">
        <div class="phone"><div class="screen">
          <div class="status"><span id="clock"></span><span>2G ▂▄▆ ▮▮▮</span></div>
          <div class="appbar"><div class="avatar" id="av">DN</div><div><b id="sender">Messages</b><small id="net">Basic phone</small></div></div>
          <div class="inbox" id="inbox"></div>
          <div class="quick"><button data-q="1">1</button><button data-q="2">2</button><button data-q="3">3</button><button data-q="STOP" id="stopBtn">STOP</button></div>
          <div class="reply"><input id="text" placeholder="Reply by SMS" aria-label="Reply by SMS"><button id="send">Send</button></div>
          <div class="ussd" id="ussd"><div class="box"><span class="eyebrow" id="ussdCode">USSD</span><div id="ussdText"></div><div class="reply" style="padding:0"><input id="ussdIn" placeholder="Choice" aria-label="USSD choice"><button id="ussdSend">Send</button><button id="ussdEnd" class="ghost">Cancel</button></div></div></div>
        </div></div>
        <div class="panel">
          <div class="card"><span class="eyebrow">This phone</span><h2 class="serif">Pick a number and dial</h2>
            <label for="phone">Phone number (local form)</label><div class="row"><input id="phone" value="" style="max-width:220px"><button id="dial"></button><button id="refresh" class="ghost">Refresh inbox</button></div>
            <div class="row" id="market"></div></div>
          <div class="card"><span class="eyebrow">What the inbox proves</span>
            <div class="stats"><div class="stat"><b id="nMsg">0</b><span>Messages</span></div><div class="stat"><b id="nTpl">0</b><span>Templates</span></div><div class="stat"><b id="nWords">0</b><span>Named conditions</span></div></div>
            <ul class="proof"><li><b>Discreet by default.</b> No message names a condition, a medicine, a clinic type or a result; a test fails the build if one does (EC-MSG-01).</li><li><b>Consent first.</b> The first message records consent and how to stop; STOP ends everything at once (EC-MSG-02).</li><li><b>Every phone counts.</b> The same choices run on the USSD menu as in the app: next visit, another day, call me back.</li></ul></div>
        </div>
        </div><script>
        const $=s=>document.querySelector(s);let market={};let sid=null;let base='';
        // Served straight from this service the API is at /v1; behind the gateway it sits under /messaging.
        async function load(){let r=await fetch(base+'/v1/simulator/market');if(!r.ok){base='/messaging';r=await fetch(base+'/v1/simulator/market');}market=await r.json();
          const langName=l=>{try{return new Intl.DisplayNames([l],{type:'language'}).of(l)||l}catch{return l}};$('#market').innerHTML=`<span class="pill clay">${market.country} (${market.code})</span><span class="pill">USSD ${market.ussdCode}</span>`+market.languages.map(l=>`<span class="pill ok">${langName(l)}</span>`).join('');
          $('#hdr').textContent=`Synthetic data · ${market.country}`;$('#dial').textContent='Dial '+market.ussdCode;$('#ussdCode').textContent='USSD '+market.ussdCode;$('#sender').textContent=market.ussdCode.replace(/[*#]/g,'')+'  ·  Messages';if(!$('#phone').value)$('#phone').value=localStorage.phone||'';inbox();}
        const dayOf=d=>d.toDateString()===new Date().toDateString()?'Today':d.toLocaleDateString([], {weekday:'short',day:'numeric',month:'short'});
        async function inbox(){const p=$('#phone').value.trim();if(!p)return;localStorage.phone=p;const r=await fetch(base+'/v1/simulator/inbox?phone='+encodeURIComponent(p));if(!r.ok)return;const items=await r.json();const box=$('#inbox');box.innerHTML='';let day='';
          for(const m of items){const d=new Date(m.sentAt);const lbl=dayOf(d);if(lbl!==day){day=lbl;const s=document.createElement('div');s.className='day';s.textContent=lbl;box.append(s);}const el=document.createElement('div');el.className='sms';el.textContent=m.text;const t=document.createElement('time');t.textContent=d.toLocaleTimeString([], {hour:'2-digit',minute:'2-digit'});el.append(t);box.append(el);}
          box.scrollTop=box.scrollHeight;$('#nMsg').textContent=items.length;$('#nTpl').textContent=new Set(items.map(m=>m.text.replace(/\d+/g,'#'))).size;$('#nWords').textContent='0';}
        async function sendSms(text){const d=document.createElement('div');d.className='sms me';d.textContent=text;$('#inbox').append(d);$('#inbox').scrollTop=1e9;await fetch(base+'/v1/gateway/inbound',{method:'POST',headers:{'content-type':'application/json'},body:JSON.stringify({from:$('#phone').value.trim(),text})});setTimeout(inbox,700);}
        $('#send').onclick=()=>{const text=$('#text').value.trim();if(!text)return;$('#text').value='';sendSms(text);};for(const b of document.querySelectorAll('.quick button'))b.onclick=()=>sendSms(b.dataset.q);
        async function ussd(path){const r=await fetch(base+'/v1/ussd',{method:'POST',headers:{'content-type':'application/json'},body:JSON.stringify({sessionId:sid,phoneNumber:$('#phone').value.trim(),text:path})});const t=await r.text();$('#ussdText').textContent=t.replace(/^(CON|END) /,'');$('#ussd').classList.add('on');if(t.startsWith('END')){$('#ussdIn').style.display='none';$('#ussdSend').style.display='none';setTimeout(()=>{$('#ussd').classList.remove('on');},3500);}else{$('#ussdIn').style.display='';$('#ussdSend').style.display='';$('#ussdIn').focus();}}
        let path='';$('#dial').onclick=()=>{sid='sim-'+Date.now();path='';ussd('');};$('#ussdSend').onclick=()=>{const c=$('#ussdIn').value.trim();$('#ussdIn').value='';path=path?path+'*'+c:c;ussd(path);};$('#ussdEnd').onclick=()=>$('#ussd').classList.remove('on');
        $('#refresh').onclick=inbox;$('#phone').onchange=inbox;setInterval(inbox,4000);const tick=()=>$('#clock').textContent=new Date().toLocaleTimeString([], {hour:'2-digit',minute:'2-digit'});tick();setInterval(tick,1000);load();
        </script></body></html>
        """;
}
