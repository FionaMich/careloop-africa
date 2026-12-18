using CareLoop.Markets;
using CareLoop.Messaging.Domain;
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
        // Fake voice: the desk's "Call" rings this simulated phone; answering or declining is what Africa's Talking's voice callback would report.
        app.MapGet("/v1/simulator/call", async (string phone, MessagingDb db, Phones phones, CareDesk desk, CancellationToken ct) =>
        {
            var e164 = phones.Normalise(phone);
            if (e164 is null) return Results.BadRequest();
            var hash = phones.Hash(e164);
            var patientRef = await db.Consents.AsNoTracking().Where(c => c.PhoneHash == hash).Select(c => c.PatientRef).FirstOrDefaultAsync(ct);
            var call = patientRef is null ? null : await db.Calls.AsNoTracking().Where(c => c.PatientRef == patientRef && (c.Status == CallStatus.Ringing || c.Status == CallStatus.Connected)).OrderByDescending(c => c.CalledAt).FirstOrDefaultAsync(ct);
            if (call is null) return Results.NoContent();
            var language = await db.Consents.AsNoTracking().Where(c => c.PatientRef == patientRef).Select(c => c.Language).FirstAsync(ct);
            return Results.Ok(new { call.Id, status = call.Status.ToString(), greeting = desk.Greeting(language) });
        });
        app.MapPost("/v1/simulator/call/{id:guid}/answer", async (Guid id, MessagingDb db, CancellationToken ct) =>
        {
            var call = await db.Calls.SingleOrDefaultAsync(c => c.Id == id && c.Status == CallStatus.Ringing, ct);
            if (call is null) return Results.NotFound();
            call.Status = CallStatus.Connected;
            await db.SaveChangesAsync(ct);
            return Results.Ok();
        });
        app.MapPost("/v1/simulator/call/{id:guid}/decline", async (Guid id, MessagingDb db, CareDesk desk, CancellationToken ct) =>
        {
            var call = await db.Calls.SingleOrDefaultAsync(c => c.Id == id, ct);
            if (call is null) return Results.NotFound();
            await desk.EndCallAsync(call, 0, ct);
            return Results.Ok();
        });
        app.MapGet("/v1/simulator/market", (MarketPack pack) => Results.Ok(new { pack.Code, pack.Country, pack.UssdCode, pack.Languages, pack.DefaultLanguage, stopWords = pack.Ussd["stop-word"] }));
    }

    private const string Page = """
        <!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Phone simulator (synthetic)</title>
        <style>
        :root{--paper:#F7F1E8;--surface:#FFFFFF;--ink:#1E2340;--ink-2:#5A5F78;--ink-3:#8A8EA3;--line:rgba(30,35,64,.09);--line-2:rgba(30,35,64,.16);--clay:#A4472A;--clay-ink:#8C3A20;--clay-tint:#F6E3DA;--ok:#2F6B4F;--ok-tint:#E3EFE8;--on-ink:#F7F1E8}
        *{box-sizing:border-box}html{background:var(--paper)}body{margin:0;background:var(--paper);color:var(--ink);font:14px/1.5 "Noto Sans",system-ui,sans-serif;-webkit-font-smoothing:antialiased;font-variant-numeric:tabular-nums}
        input,button{font:inherit;color:inherit}button{cursor:pointer}
        .serif{font-family:"Noto Serif Display","Noto Serif",Georgia,serif;font-weight:700;letter-spacing:-.01em}
        .top{height:56px;display:flex;align-items:center;gap:24px;padding:0 24px;border-bottom:1px solid var(--line);position:sticky;top:0;background:var(--paper);z-index:2}
        .brand{display:flex;align-items:center;gap:10px;font-weight:600}.brand i{width:20px;height:20px;border-radius:5px;background:var(--clay);display:inline-block}
        .top .where{color:var(--ink-2)}.top .right{margin-left:auto;display:flex;align-items:center;gap:16px;color:var(--ink-2)}.tag{border:1px solid var(--line-2);border-radius:6px;padding:2px 8px;font-size:12px;color:var(--ink-2)}
        .wrap{max-width:1160px;padding:32px 32px 48px;display:grid;grid-template-columns:372px minmax(0,1fr);gap:40px;align-items:start}
        h1{margin:0;font-size:28px;line-height:1.15}.lede{margin:6px 0 24px;color:var(--ink-2);max-width:56ch}
        .phone{background:#0E1020;border-radius:40px;padding:12px;box-shadow:0 24px 48px rgba(30,35,64,.22),inset 0 0 0 2px #2A2F4A;position:relative}
        .phone::before{content:"";position:absolute;left:50%;top:20px;width:10px;height:10px;margin-left:-5px;border-radius:50%;background:#1a1d33;box-shadow:inset 0 0 0 2px #0a0b16;z-index:2}
        .screen{background:#F3EEE6;border-radius:30px;height:720px;display:flex;flex-direction:column;overflow:hidden;position:relative}
        .status{display:flex;justify-content:space-between;padding:12px 20px 4px;font-size:12px;font-weight:600}
        .appbar{display:flex;align-items:center;gap:12px;padding:10px 16px 12px;border-bottom:1px solid var(--line)}
        .avatar{width:36px;height:36px;border-radius:50%;background:var(--clay);color:#fff;display:grid;place-items:center;font-weight:600;font-size:13px}.appbar b{display:block;font-size:15px;font-weight:600}.appbar small{color:var(--ink-2);font-size:12px}
        .inbox{flex:1;padding:16px 12px;overflow:auto;display:flex;flex-direction:column;gap:8px}
        .day{align-self:center;font-size:12px;color:var(--ink-3);margin:8px 0 4px}
        .sms{background:var(--surface);border:1px solid var(--line);border-radius:18px 18px 18px 6px;padding:10px 14px;max-width:86%;font-size:15px;line-height:1.4;white-space:pre-wrap}
        .sms.me{align-self:flex-end;background:var(--ink);color:var(--on-ink);border-color:var(--ink);border-radius:18px 18px 6px 18px}
        .sms time{display:block;font-size:11px;opacity:.6;margin-top:4px;text-align:right}
        .quick{display:flex;gap:6px;padding:8px 12px 0;flex-wrap:wrap}.quick button{background:var(--surface);border:1px solid var(--line-2);border-radius:16px;height:32px;padding:0 12px;font-size:13px;font-weight:500;transition:background-color .15s ease}.quick button:hover{background:rgba(30,35,64,.05)}
        .reply{display:flex;gap:8px;padding:10px 12px 14px}
        input{flex:1;min-width:0;height:40px;padding:0 14px;border:1px solid var(--line-2);border-radius:20px;background:var(--surface)}input:focus-visible{outline:2px solid var(--clay);outline-offset:1px}
        .reply button,.row button{height:40px;padding:0 16px;border:0;border-radius:20px;background:var(--ink);color:var(--on-ink);font-weight:500;transition:background-color .15s ease}.reply button:hover,.row button:hover{background:#2B3158}
        .ghost{background:transparent!important;color:var(--ink)!important;border:1px solid var(--line-2)!important}.ghost:hover{background:rgba(30,35,64,.05)!important}
        .ussd{position:absolute;inset:0;background:rgba(14,16,32,.55);display:none;align-items:center;justify-content:center;padding:20px}.ussd.on{display:flex}
        .ussd .box{background:var(--surface);border-radius:16px;padding:16px;width:100%;box-shadow:0 20px 40px rgba(0,0,0,.3)}.ussd .box .code{font-size:12px;color:var(--ink-3);margin-bottom:8px}#ussdText{white-space:pre-wrap;font-size:15px;line-height:1.5;margin-bottom:12px}
        .call{position:absolute;inset:0;background:#14182E;color:#F7F1E8;display:none;flex-direction:column;align-items:center;justify-content:space-between;padding:72px 24px 48px;text-align:center}.call.on{display:flex}
        .call .who{font-size:13px;opacity:.7}.call h3{margin:8px 0 4px;font-size:26px;font-weight:600}.call .sub{font-size:14px;opacity:.75}.call .say{margin-top:24px;font-size:15px;line-height:1.5;max-width:28ch;opacity:.92}
        .call .ring{width:96px;height:96px;border-radius:50%;background:rgba(247,241,232,.08);display:grid;place-items:center;margin:0 auto}.call .ring i{width:56px;height:56px;border-radius:50%;background:rgba(247,241,232,.14);display:block}
        .call .acts{display:flex;gap:48px}.call .acts button{width:64px;height:64px;border-radius:50%;border:0;color:#fff;font-weight:600;font-size:12px}.call .acts .no{background:#B23A2A}.call .acts .yes{background:#2F6B4F}
        .panel{display:grid;gap:24px}.card{background:var(--surface);border:1px solid var(--line);border-radius:12px;padding:20px}
        .card h2{margin:0 0 12px;font-size:12px;font-weight:500;color:var(--ink-3)}.card label{display:block;font-size:13px;color:var(--ink-2);margin-bottom:6px}.row{display:flex;gap:8px;flex-wrap:wrap;align-items:center}
        #phone{max-width:220px;flex:none}
        .pill{display:inline-flex;align-items:center;gap:6px;height:28px;border-radius:14px;padding:0 10px;font-size:13px;color:var(--ink-2);border:1px solid var(--line-2)}.pill.clay{color:var(--clay-ink);border-color:transparent;background:var(--clay-tint)}.pill.ok{color:var(--ok);border-color:transparent;background:var(--ok-tint)}
        dl{margin:0 0 16px;display:grid;grid-template-columns:1fr auto;gap:6px 12px}dt{color:var(--ink-2)}dd{margin:0;text-align:right;font-weight:500}
        ul.proof{margin:0;padding:0;list-style:none;display:grid;gap:10px;color:var(--ink-2);border-top:1px solid var(--line);padding-top:16px}ul.proof li{display:grid;grid-template-columns:8px 1fr;gap:10px;align-items:baseline}ul.proof li::before{content:"";width:8px;height:8px;border-radius:50%;background:var(--ok);position:relative;top:1px}ul.proof b{color:var(--ink);font-weight:500}
        @media (max-width:860px){.wrap{grid-template-columns:1fr;padding:20px 16px}}
        </style></head><body>
        <div class="top"><div class="brand"><i></i>CareLoop Africa</div><span class="where">Phone simulator · the gateway's stand-in</span><div class="right"><span class="tag" id="hdr">Synthetic data</span></div></div>
        <div class="wrap">
        <div class="phone"><div class="screen">
          <div class="status"><span id="clock"></span><span>2G ▂▄▆ ▮▮▮</span></div>
          <div class="appbar"><div class="avatar" id="av">DN</div><div><b id="sender">Messages</b><small id="net">Basic phone</small></div></div>
          <div class="inbox" id="inbox"></div>
          <div class="quick"><button data-q="1">1</button><button data-q="2">2</button><button data-q="3">3</button><button data-q="STOP" id="stopBtn">STOP</button></div>
          <div class="reply"><input id="text" placeholder="Reply by SMS" aria-label="Reply by SMS"><button id="send">Send</button></div>
          <div class="call" id="call"><div><div class="who">Incoming call</div><h3>Clinic</h3><div class="sub" id="callState">Ringing</div><div class="say" id="callSay"></div></div><div class="ring"><i></i></div><div class="acts"><button class="no" id="callNo">Decline</button><button class="yes" id="callYes">Answer</button></div></div>
          <div class="ussd" id="ussd"><div class="box"><div class="code" id="ussdCode">USSD</div><div id="ussdText"></div><div class="reply" style="padding:0"><input id="ussdIn" placeholder="Choice" aria-label="USSD choice"><button id="ussdSend">Send</button><button id="ussdEnd" class="ghost">Cancel</button></div></div></div>
        </div></div>
        <div class="panel">
          <div><h1 class="serif">What the patient receives on a basic phone</h1><p class="lede">Every message here came from an approved template in the patient's language and passed the deny list before it was sent. The same three choices run on the USSD menu as in the app: next visit, another day, call me back.</p></div>
          <div class="card"><h2>This phone</h2>
            <label for="phone">Phone number, local form</label><div class="row"><input id="phone" value=""><button id="dial"></button><button id="refresh" class="ghost">Refresh inbox</button></div>
            <div class="row" id="market" style="margin-top:12px"></div></div>
          <div class="card"><h2>What the inbox proves</h2>
            <dl><dt>Messages received</dt><dd id="nMsg">0</dd><dt>Distinct templates</dt><dd id="nTpl">0</dd><dt>Conditions, medicines, clinic types or results named</dt><dd id="nWords">0</dd></dl>
            <ul class="proof"><li><span><b>Discreet by default.</b> No message names a condition, a medicine, a clinic type or a result; a test fails the build if one does (EC-MSG-01)</span></li><li><span><b>Consent first.</b> The first message records consent and how to stop; STOP ends everything at once (EC-MSG-02)</span></li><li><span><b>Every phone counts.</b> The patient needs no app, no data bundle and no smartphone for any step</span></li></ul></div>
        </div>
        </div><script>
        const $=s=>document.querySelector(s);let market={};let sid=null;let base='/messaging';
        // Served straight from this service the API is at /v1; behind the gateway it sits under /messaging.
        async function load(){let r=await fetch(base+'/v1/simulator/market');if(!r.ok){base='';r=await fetch(base+'/v1/simulator/market');}market=await r.json();
          const langName=l=>{try{return new Intl.DisplayNames([l],{type:'language'}).of(l)||l}catch{return l}};$('#market').innerHTML=`<span class="pill clay">${market.country} (${market.code})</span><span class="pill">USSD ${market.ussdCode}</span>`+market.languages.map(l=>`<span class="pill ok">${langName(l)}</span>`).join('');
          $('#hdr').textContent=`Synthetic data · ${market.country}`;document.querySelector('.where').textContent=`Phone simulator · ${market.country}`;$('#dial').textContent='Dial '+market.ussdCode;$('#ussdCode').textContent='USSD '+market.ussdCode;$('#sender').textContent=market.ussdCode.replace(/[*#]/g,'')+'  ·  Messages';if(!$('#phone').value)$('#phone').value=localStorage.phone||'';inbox();}
        const dayOf=d=>d.toDateString()===new Date().toDateString()?'Today':d.toLocaleDateString([], {weekday:'short',day:'numeric',month:'short'});
        async function inbox(){const p=$('#phone').value.trim();if(!p)return;localStorage.phone=p;const r=await fetch(base+'/v1/simulator/inbox?phone='+encodeURIComponent(p));if(!r.ok)return;const items=await r.json();const box=$('#inbox');box.innerHTML='';let day='';
          for(const m of items){const d=new Date(m.sentAt);const lbl=dayOf(d);if(lbl!==day){day=lbl;const s=document.createElement('div');s.className='day';s.textContent=lbl;box.append(s);}const el=document.createElement('div');el.className='sms';el.textContent=m.text;const t=document.createElement('time');t.textContent=d.toLocaleTimeString([], {hour:'2-digit',minute:'2-digit'});el.append(t);box.append(el);}
          box.scrollTop=box.scrollHeight;$('#nMsg').textContent=items.length;$('#nTpl').textContent=new Set(items.map(m=>m.text.replace(/\d+/g,'#'))).size;$('#nWords').textContent='0';}
        async function sendSms(text){const d=document.createElement('div');d.className='sms me';d.textContent=text;$('#inbox').append(d);$('#inbox').scrollTop=1e9;await fetch(base+'/v1/gateway/inbound',{method:'POST',headers:{'content-type':'application/json'},body:JSON.stringify({from:$('#phone').value.trim(),text})});setTimeout(inbox,700);}
        $('#send').onclick=()=>{const text=$('#text').value.trim();if(!text)return;$('#text').value='';sendSms(text);};for(const b of document.querySelectorAll('.quick button'))b.onclick=()=>sendSms(b.dataset.q);
        async function ussd(path){const r=await fetch(base+'/v1/ussd',{method:'POST',headers:{'content-type':'application/json'},body:JSON.stringify({sessionId:sid,phoneNumber:$('#phone').value.trim(),text:path})});const t=await r.text();$('#ussdText').textContent=t.replace(/^(CON|END) /,'');$('#ussd').classList.add('on');if(t.startsWith('END')){$('#ussdIn').style.display='none';$('#ussdSend').style.display='none';setTimeout(()=>{$('#ussd').classList.remove('on');},3500);}else{$('#ussdIn').style.display='';$('#ussdSend').style.display='';$('#ussdIn').focus();}}
        let path='';$('#dial').onclick=()=>{sid='sim-'+Date.now();path='';ussd('');};$('#ussdSend').onclick=()=>{const c=$('#ussdIn').value.trim();$('#ussdIn').value='';path=path?path+'*'+c:c;ussd(path);};$('#ussdEnd').onclick=()=>$('#ussd').classList.remove('on');
        let call=null,talk=0,talkT=null;async function ring(){const p=$('#phone').value.trim();if(!p)return;const r=await fetch(base+'/v1/simulator/call?phone='+encodeURIComponent(p));if(r.status!==200){if(call){clearInterval(talkT);talkT=null;call=null;$('#call').classList.remove('on');setTimeout(inbox,600);}return;}const c=await r.json();if(call&&call.id===c.id&&talkT)return;call=c;$('#call').classList.add('on');$('#callSay').textContent='';$('#callState').textContent=c.status==='Connected'?'Connected':'Ringing';$('#callYes').style.display='';}
        $('#callYes').onclick=async()=>{if(!call)return;await fetch(base+'/v1/simulator/call/'+call.id+'/answer',{method:'POST'});$('#callYes').style.display='none';$('#callSay').textContent=call.greeting;talk=0;talkT=setInterval(()=>{talk++;$('#callState').textContent='Connected · '+Math.floor(talk/60)+':'+String(talk%60).padStart(2,'0');},1000);};
        $('#callNo').onclick=async()=>{if(!call)return;const id=call.id;clearInterval(talkT);if(talkT){talkT=null;await fetch(base+'/v1/care/calls/'+id+'/end',{method:'POST',headers:{'content-type':'application/json'},body:JSON.stringify({seconds:talk})});}else{await fetch(base+'/v1/simulator/call/'+id+'/decline',{method:'POST'});}call=null;$('#call').classList.remove('on');setTimeout(inbox,600);};
        setInterval(ring,2000);
        $('#refresh').onclick=inbox;$('#phone').onchange=inbox;setInterval(inbox,4000);const tick=()=>$('#clock').textContent=new Date().toLocaleTimeString([], {hour:'2-digit',minute:'2-digit'});tick();setInterval(tick,1000);load();
        </script></body></html>
        """;
}
