using CareLoop.Markets;
using CareLoop.Messaging.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace CareLoop.Messaging.Api;

/// <summary>
/// The web phone simulator for the demo: what the fake gateway sent to a number, an SMS reply box and a USSD dialer.
/// Development only (<c>Simulator:Enabled</c>); it is the one place the plain number is accepted, because the person
/// typing it is holding the simulated phone.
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
        :root{--paper:#F7F1E8;--ink:#1E2340;--muted:#5A5F78;--clay:#A4472A;--line:#E6DED2}
        body{margin:0;background:var(--paper);color:var(--ink);font:16px/1.4 "Noto Sans",system-ui,sans-serif;display:flex;justify-content:center;padding:24px}
        .wrap{max-width:900px;width:100%;display:grid;grid-template-columns:360px 1fr;gap:28px}
        .phone{background:#111;border-radius:36px;padding:18px 14px;box-shadow:0 20px 60px rgba(0,0,0,.25)}
        .screen{background:#fff;border-radius:24px;min-height:600px;display:flex;flex-direction:column;overflow:hidden}
        .bar{padding:10px 16px;font-size:12px;color:var(--muted);display:flex;justify-content:space-between;border-bottom:1px solid var(--line)}
        .inbox{flex:1;padding:12px;overflow:auto;display:flex;flex-direction:column;gap:8px}
        .sms{background:#EEE9DF;border-radius:16px 16px 16px 4px;padding:10px 12px;max-width:85%;font-size:15px;white-space:pre-wrap}
        .sms.me{align-self:flex-end;background:var(--clay);color:#fff;border-radius:16px 16px 4px 16px}
        .sms time{display:block;font-size:11px;opacity:.65;margin-top:4px}
        .reply{display:flex;gap:8px;padding:10px;border-top:1px solid var(--line)}input,button{font:inherit}
        input{flex:1;padding:10px 12px;border:1px solid #C9C2B4;border-radius:12px}button{padding:10px 14px;border:0;border-radius:12px;background:var(--ink);color:#fff;cursor:pointer}
        .ussd{position:absolute;inset:0;background:rgba(0,0,0,.55);display:none;align-items:center;justify-content:center}.ussd.on{display:flex}
        .ussd .box{background:#fff;border-radius:12px;padding:16px;width:300px;white-space:pre-wrap;font-size:15px}
        .panel h1{margin:0 0 4px;font-size:24px}.panel p{color:var(--muted);margin:0 0 14px}.panel label{display:block;font-size:13px;color:var(--muted);margin-top:12px}
        .syn{color:var(--clay);font-weight:700;font-size:13px}.rel{position:relative}
        </style></head><body><div class="wrap">
        <div class="phone"><div class="screen rel"><div class="bar"><span id="net">Basic phone</span><span id="clock"></span></div>
        <div class="inbox" id="inbox"></div>
        <div class="reply"><input id="text" placeholder="Reply by SMS (1, 2, 3 or STOP)"><button id="send">Send</button></div>
        <div class="ussd" id="ussd"><div class="box"><div id="ussdText"></div><div class="reply" style="padding:10px 0 0;border:0"><input id="ussdIn" placeholder="Choice"><button id="ussdSend">Send</button><button id="ussdEnd" style="background:#888">Cancel</button></div></div></div>
        </div></div>
        <div class="panel"><span class="syn">Synthetic data</span><h1>Phone simulator</h1><p>Stands in for the SMS and USSD gateway. Every message here came from an approved template and passed the deny list.</p>
        <label>Phone number (local form)</label><input id="phone" value=""><label>Dial</label><div style="display:flex;gap:8px;margin-top:4px"><button id="dial"></button><button id="refresh" style="background:#5A5F78">Refresh inbox</button></div>
        <label>Market</label><div id="market"></div></div>
        </div><script>
        const $=s=>document.querySelector(s);let market={};let sid=null;let base='';
        // Served straight from this service the API is at /v1; behind the gateway it sits under /messaging.
        async function load(){let r=await fetch(base+'/v1/simulator/market');if(!r.ok){base='/messaging';r=await fetch(base+'/v1/simulator/market');}market=await r.json();$('#market').textContent=`${market.country} (${market.code}), USSD ${market.ussdCode}, languages ${market.languages.join(', ')}`;$('#dial').textContent='Dial '+market.ussdCode;if(!$('#phone').value)$('#phone').value=localStorage.phone||'';inbox();}
        async function inbox(){const p=$('#phone').value.trim();if(!p)return;localStorage.phone=p;const r=await fetch(base+'/v1/simulator/inbox?phone='+encodeURIComponent(p));if(!r.ok)return;const items=await r.json();const box=$('#inbox');box.innerHTML='';for(const m of items){const d=document.createElement('div');d.className='sms';d.textContent=m.text;const t=document.createElement('time');t.textContent=new Date(m.sentAt).toLocaleTimeString([], {hour:'2-digit',minute:'2-digit'});d.append(t);box.append(d);}box.scrollTop=box.scrollHeight;}
        $('#send').onclick=async()=>{const text=$('#text').value.trim();if(!text)return;const d=document.createElement('div');d.className='sms me';d.textContent=text;$('#inbox').append(d);$('#text').value='';await fetch(base+'/v1/gateway/inbound',{method:'POST',headers:{'content-type':'application/json'},body:JSON.stringify({from:$('#phone').value.trim(),text})});setTimeout(inbox,500);};
        async function ussd(path){const r=await fetch(base+'/v1/ussd',{method:'POST',headers:{'content-type':'application/json'},body:JSON.stringify({sessionId:sid,phoneNumber:$('#phone').value.trim(),text:path})});const t=await r.text();$('#ussdText').textContent=t.replace(/^(CON|END) /,'');$('#ussd').classList.add('on');if(t.startsWith('END')){$('#ussdIn').style.display='none';$('#ussdSend').style.display='none';setTimeout(()=>{$('#ussd').classList.remove('on');},3500);}else{$('#ussdIn').style.display='';$('#ussdSend').style.display='';$('#ussdIn').focus();}}
        let path='';$('#dial').onclick=()=>{sid='sim-'+Date.now();path='';ussd('');};$('#ussdSend').onclick=()=>{const c=$('#ussdIn').value.trim();$('#ussdIn').value='';path=path?path+'*'+c:c;ussd(path);};$('#ussdEnd').onclick=()=>$('#ussd').classList.remove('on');
        $('#refresh').onclick=inbox;$('#phone').onchange=inbox;setInterval(inbox,4000);setInterval(()=>$('#clock').textContent=new Date().toLocaleTimeString([], {hour:'2-digit',minute:'2-digit'}),1000);load();
        </script></body></html>
        """;
}
