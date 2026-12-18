namespace CareLoop.Messaging.Api;

/// <summary>
/// The care desk console at /care: campaigns, airtime and data thanks, call-backs, SMS chat, the delivery log and the
/// approval codes, on the same paper-and-ink tokens as the worklist and the simulator. Every value is written with
/// textContent or escaped first, because chat text comes from patients.
/// </summary>
public static class CarePage
{
    public static void MapCarePage(this WebApplication app) => app.MapGet("/care", () => Results.Content(Page, "text/html; charset=utf-8"));

    private const string Page = """
        <!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Care desk (synthetic)</title>
        <style>
        :root{--paper:#F7F1E8;--surface:#FFFFFF;--ink:#1E2340;--ink-2:#5A5F78;--ink-3:#8A8EA3;--line:rgba(30,35,64,.09);--line-2:rgba(30,35,64,.16);--clay:#A4472A;--clay-ink:#8C3A20;--clay-tint:#F6E3DA;--ok:#2F6B4F;--ok-tint:#E3EFE8;--warn:#8A5A12;--warn-tint:#F6EBD5;--bad:#9B2C22;--bad-tint:#F5DEDA;--on-ink:#F7F1E8}
        *{box-sizing:border-box}html{background:var(--paper)}body{margin:0;color:var(--ink);font:14px/1.5 "Noto Sans",system-ui,sans-serif;-webkit-font-smoothing:antialiased;font-variant-numeric:tabular-nums}
        input,button,select,textarea{font:inherit;color:inherit}button{cursor:pointer}
        .serif{font-family:"Noto Serif Display","Noto Serif",Georgia,serif;font-weight:700;letter-spacing:-.01em}
        .top{height:56px;display:flex;align-items:center;gap:24px;padding:0 24px;border-bottom:1px solid var(--line);position:sticky;top:0;background:var(--paper);z-index:3}
        .brand{display:flex;align-items:center;gap:10px;font-weight:600}.brand i{width:20px;height:20px;border-radius:5px;background:var(--clay);display:inline-block}
        .top .where{color:var(--ink-2)}.top .right{margin-left:auto;display:flex;align-items:center;gap:12px;color:var(--ink-2)}
        .tag{border:1px solid var(--line-2);border-radius:6px;padding:2px 8px;font-size:12px;color:var(--ink-2)}
        .me{display:flex;align-items:center;gap:8px}.me input{width:180px;height:32px}
        .shell{display:grid;grid-template-columns:220px minmax(0,1fr);max-width:1480px}
        nav{position:sticky;top:56px;align-self:start;padding:24px 12px 24px 24px;display:grid;gap:2px}
        nav a{display:flex;align-items:center;justify-content:space-between;height:34px;padding:0 10px;border-radius:8px;color:var(--ink-2);text-decoration:none;transition:background-color .15s ease,color .15s ease}nav a:hover{background:rgba(30,35,64,.05);color:var(--ink)}
        nav a b{font-weight:500;font-size:12px;color:var(--clay-ink);background:var(--clay-tint);border-radius:9px;padding:0 7px;line-height:18px}nav .sec{font-size:12px;color:var(--ink-3);padding:16px 10px 6px}
        main{padding:28px 32px 64px;display:grid;gap:28px;min-width:0}
        h1{margin:0;font-size:30px;line-height:1.15}.lede{margin:6px 0 0;color:var(--ink-2);max-width:72ch}
        .banner{display:flex;align-items:center;gap:12px;flex-wrap:wrap;margin-top:16px}
        .pill{display:inline-flex;align-items:center;gap:6px;height:26px;border-radius:13px;padding:0 10px;font-size:12px;color:var(--ink-2);border:1px solid var(--line-2);white-space:nowrap}
        .pill.clay{color:var(--clay-ink);border-color:transparent;background:var(--clay-tint)}.pill.ok{color:var(--ok);border-color:transparent;background:var(--ok-tint)}.pill.warn{color:var(--warn);border-color:transparent;background:var(--warn-tint)}.pill.bad{color:var(--bad);border-color:transparent;background:var(--bad-tint)}
        .dot{width:8px;height:8px;border-radius:50%;background:currentColor;display:inline-block}
        .stats{display:grid;grid-template-columns:repeat(6,minmax(0,1fr));gap:12px}
        .stat{background:var(--surface);border:1px solid var(--line);border-radius:12px;padding:16px}.stat span{display:block;font-size:12px;color:var(--ink-2)}.stat b{display:block;font-size:26px;font-weight:500;margin-top:4px;line-height:1.1}.stat small{display:block;color:var(--ink-3);font-size:12px;margin-top:4px}
        .card{background:var(--surface);border:1px solid var(--line);border-radius:14px;padding:20px 24px;scroll-margin-top:72px}
        .card header{display:flex;align-items:baseline;justify-content:space-between;gap:16px;margin-bottom:4px}.card h2{margin:0;font-size:20px}.card .hint{margin:0 0 16px;color:var(--ink-2);max-width:80ch}
        .grid2{display:grid;grid-template-columns:minmax(0,5fr) minmax(0,7fr);gap:24px;align-items:start}
        label{display:block;font-size:12px;color:var(--ink-2);margin:0 0 6px}
        input,select,textarea{width:100%;height:36px;padding:0 12px;border:1px solid var(--line-2);border-radius:8px;background:var(--surface)}textarea{height:72px;padding:8px 12px;resize:vertical}
        input:focus-visible,select:focus-visible,textarea:focus-visible,button:focus-visible{outline:2px solid var(--clay);outline-offset:1px}
        .field{margin-bottom:12px}.row{display:flex;gap:8px;align-items:center;flex-wrap:wrap}
        .btn{height:34px;padding:0 14px;border:0;border-radius:8px;background:var(--ink);color:var(--on-ink);font-weight:500;transition:background-color .15s ease;white-space:nowrap}.btn:hover{background:#2B3158}
        .btn.ghost{background:transparent;color:var(--ink);border:1px solid var(--line-2)}.btn.ghost:hover{background:rgba(30,35,64,.05)}.btn.clay{background:var(--clay)}.btn.clay:hover{background:var(--clay-ink)}
        .btn:disabled{opacity:.45;cursor:not-allowed}
        .preview{background:#F3EEE6;border-radius:14px 14px 14px 4px;padding:12px 14px;font-size:14px;white-space:pre-wrap;border:1px solid var(--line)}
        table{width:100%;border-collapse:collapse}th{text-align:left;font-weight:500;font-size:12px;color:var(--ink-3);padding:0 12px 8px 0;border-bottom:1px solid var(--line)}td{padding:10px 12px 10px 0;border-bottom:1px solid var(--line);vertical-align:middle}tr:last-child td{border-bottom:0}
        .mono{font-family:"JetBrains Mono",ui-monospace,monospace;font-size:12px;color:var(--ink-2)}.muted{color:var(--ink-3)}.num{text-align:right}
        .stamp{display:inline-flex;align-items:center;gap:6px;font-size:12px;color:var(--ink-2)}.stamp i{width:14px;height:14px;border-radius:50%;border:1.5px solid var(--clay);display:inline-block;position:relative}.stamp i::after{content:"";position:absolute;inset:3px;border-radius:50%;background:var(--clay)}
        .approve{display:flex;gap:6px;align-items:center}.approve input{width:96px;height:32px;letter-spacing:.2em;text-align:center}.approve .btn{height:32px}
        .meter{height:8px;border-radius:4px;background:rgba(30,35,64,.07);overflow:hidden;margin:6px 0 4px}.meter i{display:block;height:100%;background:var(--clay)}
        .chat{display:grid;grid-template-columns:240px minmax(0,1fr);border:1px solid var(--line);border-radius:12px;min-height:360px;overflow:hidden}
        .threads{border-right:1px solid var(--line);overflow:auto;max-height:420px}.threads button{display:block;width:100%;text-align:left;border:0;background:transparent;padding:12px 14px;border-bottom:1px solid var(--line);transition:background-color .15s ease}.threads button:hover,.threads button.on{background:rgba(30,35,64,.05)}.threads small{display:block;color:var(--ink-3)}
        .conv{display:flex;flex-direction:column}.msgs{flex:1;padding:16px;display:flex;flex-direction:column;gap:8px;overflow:auto;max-height:340px}
        .bubble{max-width:72%;padding:8px 12px;border-radius:14px 14px 14px 4px;background:#F3EEE6;white-space:pre-wrap}.bubble.out{align-self:flex-end;background:var(--ink);color:var(--on-ink);border-radius:14px 14px 4px 14px}.bubble small{display:block;font-size:11px;opacity:.65;margin-top:2px}
        .compose{border-top:1px solid var(--line);padding:12px;display:grid;gap:8px}.compose .row{justify-content:space-between}
        .empty{color:var(--ink-3);padding:16px 0}
        .toast{position:fixed;right:24px;bottom:24px;max-width:420px;background:var(--ink);color:var(--on-ink);padding:12px 16px;border-radius:10px;opacity:0;transform:translateY(6px);transition:opacity .2s ease,transform .2s ease;pointer-events:none}.toast.on{opacity:1;transform:none}.toast.bad{background:var(--bad)}
        ul.rules{margin:0;padding:0;list-style:none;display:grid;gap:10px;color:var(--ink-2)}ul.rules li{display:grid;grid-template-columns:8px 1fr;gap:10px;align-items:baseline}ul.rules li::before{content:"";width:8px;height:8px;border-radius:50%;background:var(--ok)}ul.rules b{color:var(--ink);font-weight:500}
        @media (max-width:1100px){.stats{grid-template-columns:repeat(3,minmax(0,1fr))}.grid2{grid-template-columns:1fr}}
        @media (max-width:820px){.shell{grid-template-columns:1fr}nav{display:none}main{padding:20px 16px}.chat{grid-template-columns:1fr}}
        </style></head><body>
        <div class="top"><div class="brand"><i></i>CareLoop Africa</div><span class="where" id="where">Care desk</span>
          <div class="right"><div class="me"><label for="me" style="margin:0">Acting as</label><input id="me" placeholder="Your name"></div><span class="tag" id="hdr">Synthetic data</span></div></div>
        <div class="shell">
        <nav><a href="#overview">Overview</a><div class="sec">Reach</div><a href="#campaigns">Campaigns<b id="nDraft" hidden></b></a><a href="#notifications">Delivery log</a>
          <div class="sec">Thank and support</div><a href="#rewards">Airtime and data<b id="nRewards" hidden></b></a><a href="#calls">Call-backs<b id="nCalls" hidden></b></a><a href="#chat">SMS chat<b id="nChats" hidden></b></a>
          <div class="sec">Control</div><a href="#verify">Approval codes</a></nav>
        <main>
          <section id="overview"><h1 class="serif">Care desk</h1><p class="lede">Everything the clinic does over a patient's own phone beyond reminders: health-day campaigns, airtime and data as thanks for a closed loop, call-backs and an SMS chat. Anything that reaches many phones or spends money waits for a second person with a code sent to their phone.</p>
            <div class="banner" id="banner"></div></section>
          <div class="stats" id="stats"></div>

          <section class="card" id="campaigns"><header><h2 class="serif">Campaigns</h2><span class="muted" id="audience"></span></header>
            <p class="hint">Only the approved campaign templates, only to patients who said yes to campaigns, in each patient's own language. The deny list runs again on every message.</p>
            <div class="grid2"><div>
              <div class="field"><label for="tpl">Template</label><select id="tpl"></select></div>
              <div class="field"><label for="day">Day</label><input id="day" maxlength="24" placeholder="Sat 9 Jan"></div>
              <div class="field"><label>What a patient receives</label><div class="preview" id="pv"></div></div>
              <button class="btn" id="draft">Draft campaign</button></div>
              <div><table><thead><tr><th>Campaign</th><th>Status</th><th class="num">Sent</th><th>Two people</th><th></th></tr></thead><tbody id="camps"></tbody></table></div></div></section>

          <section class="card" id="rewards"><header><h2 class="serif">Airtime and data</h2><span class="muted" id="cap"></span></header>
            <p class="hint">A loop closed with evidence proposes a small airtime thank-you. A second person approves it with a code; the provider's limits and today's cap are checked first. The patient's thank-you SMS goes only after the top-up is delivered.</p>
            <div class="meter"><i id="capBar" style="width:0"></i></div>
            <table><thead><tr><th>Patient</th><th>Loop</th><th>Kind</th><th class="num">Amount</th><th>Status</th><th>Proposed by</th><th>Approve</th></tr></thead><tbody id="rws"></tbody></table></section>

          <section class="card" id="calls"><header><h2 class="serif">Call-backs</h2><span class="muted" id="callMode"></span></header>
            <p class="hint">Patients who pressed 3 on USSD or SMS. The call says a neutral greeting in the patient's language, then connects to the desk. Nobody answers: the patient gets a neutral SMS with the USSD code.</p>
            <table><thead><tr><th>Patient</th><th>Asked by</th><th>Asked at</th><th>Status</th><th>Handled by</th><th></th></tr></thead><tbody id="cls"></tbody></table></section>

          <section class="card" id="chat"><header><h2 class="serif">SMS chat</h2><span class="muted">Patients write in their own words; replies are short and checked against the deny list</span></header>
            <div class="chat"><div class="threads" id="threads"></div><div class="conv"><div class="msgs" id="msgs"><div class="empty">Choose a conversation.</div></div>
              <div class="compose"><textarea id="reply" maxlength="300" placeholder="Reply by SMS" aria-label="Reply by SMS"></textarea><div class="row"><span class="muted" id="left">300 characters left</span><button class="btn" id="send" disabled>Send reply</button></div></div></div></div></section>

          <section class="card" id="notifications"><header><h2 class="serif">Delivery log</h2><span class="muted">The newest 20: template, language and status only; no text and no number</span></header>
            <table><thead><tr><th>When</th><th>Patient</th><th>Template</th><th>Language</th><th>Status</th><th>Provider</th></tr></thead><tbody id="log"></tbody></table></section>

          <section class="card" id="verify"><header><h2 class="serif">Approval codes</h2><span class="muted" id="codes"></span></header>
            <ul class="rules"><li><span><b>Six digits by SMS to the approver's registered phone.</b> Not shown here, not logged, stored only as a keyed hash</span></li><li><span><b>Five minutes, five tries, one use,</b> bound to one campaign or one reward</span></li><li><span><b>At most five codes an hour for one approval,</b> so guessing stays near one in forty thousand</span></li><li><span><b>The person who drafted cannot approve.</b> Patients sign in to the app with the same kind of code, sent to the number the clinic holds</span></li></ul></section>
          <p class="muted">Synthetic data. Template wording in languages other than English was drafted by the build agent and awaits a speaker's review.</p>
        </main></div><div class="toast" id="toast"></div>
        <script>
        const $=s=>document.querySelector(s);let base='/messaging';let chats=[];let open=null;let templates=[];
        const esc=v=>String(v??'').replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
        const me=()=>$('#me').value.trim();$('#me').value=localStorage.deskName||'Nurse Achieng';$('#me').onchange=()=>localStorage.deskName=me();
        const when=d=>{const x=new Date(d);return x.toLocaleDateString([], {day:'numeric',month:'short'})+' '+x.toLocaleTimeString([], {hour:'2-digit',minute:'2-digit'})};
        const short=s=>{s=String(s??'');return /^[0-9a-f]{8}-[0-9a-f-]{27}$/i.test(s)?s.slice(0,8):s;};
        function toast(t,bad){const e=$('#toast');e.textContent=t;e.className='toast on'+(bad?' bad':'');clearTimeout(e._t);e._t=setTimeout(()=>e.className='toast',3200);}
        async function api(path,opt){const r=await fetch(base+'/v1/care'+path,opt);if(r.status===409||r.status===400){const p=await r.json().catch(()=>({}));throw new Error(p.detail||p.reason||'Refused');}if(!r.ok&&r.status!==202)throw new Error('HTTP '+r.status);return r.status===202||r.headers.get('content-length')==='0'?null:r.json().catch(()=>null);}
        const post=(path,body)=>api(path,{method:'POST',headers:{'content-type':'application/json'},body:JSON.stringify(body||{})});
        async function act(fn,ok){try{await fn();if(ok)toast(ok);}catch(e){toast(e.message,true);}await refresh();}
        const pill=(s)=>{const m={Sent:'ok',Delivered:'ok',Done:'ok',Connected:'ok',Draft:'warn',Proposed:'warn',Waiting:'warn',Ringing:'clay',Missed:'bad',Failed:'bad',Rejected:'',Refused:'bad',Queued:''};return `<span class="pill ${m[s]??''}"><span class="dot"></span>${esc(s)}</span>`};
        function approveCell(kind,id){return `<div class="approve"><button class="btn ghost" data-code="${kind}:${id}">Send code</button><input inputmode="numeric" maxlength="6" placeholder="code" aria-label="Approval code" id="c-${id}"><button class="btn clay" data-ok="${kind}:${id}">Approve</button><button class="btn ghost" data-no="${kind}:${id}">Reject</button></div>`;}
        async function overview(){const o=await api('/overview');$('#where').textContent='Care desk · '+o.market.country;$('#hdr').textContent='Synthetic data · '+o.market.country;
          const g=o.gateway.mode==='fake'?`<span class="pill warn"><span class="dot"></span>Fake gateway · messages and calls appear in the phone simulator</span><a class="pill" href="/simulator">Open the phone simulator</a>`:`<span class="pill ok"><span class="dot"></span>Africa's Talking · ${esc(o.gateway.host)} · ${esc(o.gateway.username)}</span><span class="pill">${o.gateway.voice?'Voice on':'Voice off: no virtual number set'}</span>`;
          $('#banner').innerHTML=g+`<span class="pill clay">${esc(o.market.country)} · USSD ${esc(o.market.ussdCode)}</span>`;
          const pct=o.sent7d?Math.round(100*o.delivered7d/o.sent7d):0;
          const S=(l,v,s)=>`<div class="stat"><span>${l}</span><b>${v}</b><small>${s}</small></div>`;
          $('#stats').innerHTML=S('Reachable by SMS',o.consents,'consent recorded')+S('Said yes to campaigns',o.optedIn,'separate consent')+S('Sent this week',o.sent7d,pct+'% confirmed delivered')+S('Refused this week',o.refused7d,'consent or deny list')+S('Waiting for the desk',o.callsWaiting+o.chatsWaiting,o.callsWaiting+(o.callsWaiting===1?' call, ':' calls, ')+o.chatsWaiting+(o.chatsWaiting===1?' chat':' chats'))+S('Airtime today',`${o.airtimeToday}`,`of ${o.airtimeCap??'-'} ${esc(o.market.currency??'')} cap`);
          const badge=(id,n)=>{const e=$(id);e.hidden=!n;e.textContent=n;};badge('#nRewards',o.rewardsProposed);badge('#nCalls',o.callsWaiting);badge('#nChats',o.chatsWaiting);
          $('#audience').textContent=o.optedIn+' patients opted in';$('#codes').textContent=o.codesLastHour+' codes sent in the last hour';$('#callMode').textContent=o.gateway.voice?'Calls through Africa\'s Talking voice':'Calls ring the phone simulator';}
        function preview(){const t=templates.find(x=>x.key===$('#tpl').value);$('#pv').textContent=t?t.preview.replace('{day}',$('#day').value.trim()||'{day}'):'';}
        async function campaigns(){const list=await api('/campaigns');$('#nDraft').hidden=!list.some(c=>c.status==='Draft');$('#nDraft').textContent=list.filter(c=>c.status==='Draft').length;
          $('#camps').innerHTML=list.length?list.map(c=>`<tr><td>${esc(c.templateKey.replace('campaign-','').replace('-',' '))}<div class="muted">${esc(c.day)} · ${when(c.createdAt)}</div></td><td>${pill(c.status)}</td><td class="num">${c.status==='Sent'?c.sent+(c.refused?` <span class="muted">/ ${c.refused} refused</span>`:''):'-'}</td><td><span class="stamp"><i></i>${esc(c.createdBy)}${c.decidedBy?' · '+esc(c.decidedBy):''}</span></td><td>${c.status==='Draft'?approveCell('campaigns',c.id):''}</td></tr>`).join(''):'<tr><td colspan="5" class="empty">No campaigns yet.</td></tr>';}
        async function rewards(){const r=await api('/rewards');$('#cap').textContent=`${r.today} of ${r.cap} ${r.currency} today`;$('#capBar').style.width=Math.min(100,100*r.today/(r.cap||1))+'%';
          $('#rws').innerHTML=r.items.length?r.items.map(x=>`<tr><td class="mono">${esc(short(x.patientRef))}</td><td class="mono">${esc(short(x.loopId))}</td><td>${x.kind==='Airtime'?'Airtime':'Data'}</td><td class="num">${x.kind==='Airtime'?esc(x.unit)+' '+Number(x.amount).toFixed(2):Number(x.amount).toFixed(0)+' MB'}</td><td>${pill(x.status)}${x.providerStatus?`<div class="muted mono">${esc(x.providerStatus)}</div>`:''}</td><td><span class="stamp"><i></i>${esc(x.proposedBy)}${x.decidedBy?' · '+esc(x.decidedBy):''}</span></td><td>${x.status==='Proposed'?approveCell('rewards',x.id):(x.kind==='Airtime'&&x.status==='Delivered'?`<button class="btn ghost" data-data="${x.id}">Add data bundle</button>`:'')}</td></tr>`).join(''):'<tr><td colspan="7" class="empty">No rewards yet. Close a loop with evidence to propose one.</td></tr>';}
        async function calls(){const list=await api('/calls');$('#cls').innerHTML=list.length?list.map(c=>`<tr><td class="mono">${esc(short(c.patientRef))}</td><td>${c.channel==='ussd'?'USSD':'SMS'}</td><td>${when(c.requestedAt)}</td><td>${pill(c.status)}${c.durationSeconds?`<span class="muted"> ${c.durationSeconds}s</span>`:''}</td><td>${esc(c.handledBy??'')}</td><td>${c.status==='Waiting'||c.status==='Missed'?`<button class="btn clay" data-call="${c.id}">${c.status==='Missed'?'Call again':'Call'}</button>`:''}${c.status==='Ringing'||c.status==='Connected'?`<button class="btn ghost" data-end="${c.id}">End call</button>`:''}</td></tr>`).join(''):'<tr><td colspan="6" class="empty">Nobody has asked for a call-back.</td></tr>';}
        function drawChat(){$('#threads').innerHTML=chats.length?chats.map(t=>`<button data-t="${esc(t.patientRef)}" class="${t.patientRef===open?'on':''}"><span class="mono">${esc(short(t.patientRef))}</span>${t.waiting?' <span class="pill clay" style="height:18px">waiting</span>':''}<small>${when(t.last)}</small></button>`).join(''):'<div class="empty" style="padding:16px">No messages yet.</div>';
          const t=chats.find(x=>x.patientRef===open);$('#send').disabled=!t;if(!t)return;const box=$('#msgs');box.innerHTML='';for(const m of t.messages){const b=document.createElement('div');b.className='bubble'+(m.direction==='Out'?' out':'');b.textContent=m.text;const s=document.createElement('small');s.textContent=(m.by?m.by+' · ':'')+when(m.at);b.append(s);box.append(b);}box.scrollTop=box.scrollHeight;}
        async function chat(){chats=await api('/chats');if(!open&&chats.length)open=chats[0].patientRef;drawChat();}
        async function log(){const r=await fetch(base+'/v1/care/notifications');const list=await r.json();$('#log').innerHTML=list.map(m=>`<tr><td>${when(m.createdAt)}</td><td class="mono">${esc(short(m.patientRef))}</td><td>${esc(m.templateKey)}</td><td>${esc(m.language)}</td><td>${pill(m.status)}${m.refusedBecause?`<div class="muted">${esc(m.refusedBecause)}</div>`:''}</td><td class="mono">${esc(m.provider??'-')}</td></tr>`).join('');}
        async function refresh(){await Promise.all([overview(),campaigns(),rewards(),calls(),chat(),log()]);}
        document.addEventListener('click',e=>{const d=e.target.closest('button');if(!d)return;const ds=d.dataset;
          if(ds.code){const [k,id]=ds.code.split(':');act(()=>post(`/${k}/${id}/code`),'Code sent to the approver\'s phone');}
          if(ds.ok){const [k,id]=ds.ok.split(':');act(()=>post(`/${k}/${id}/approve`,{by:me(),code:$('#c-'+id).value}),'Approved');}
          if(ds.no){const [k,id]=ds.no.split(':');act(()=>post(`/${k}/${id}/reject`,{by:me()}),'Rejected');}
          if(ds.data)act(()=>post(`/rewards/${ds.data}/data`,{by:me()}),'Data bundle proposed');
          if(ds.call)act(()=>post(`/calls/${ds.call}/dial`,{by:me()}),'Calling');
          if(ds.end)act(()=>post(`/calls/${ds.end}/end`,{seconds:60}),'Call ended');
          if(ds.t){open=ds.t;drawChat();}});
        $('#draft').onclick=()=>act(()=>post('/campaigns',{templateKey:$('#tpl').value,day:$('#day').value,by:me()}),'Drafted; a second person approves it');
        $('#send').onclick=()=>act(async()=>{await post(`/chats/${encodeURIComponent(open)}/reply`,{by:me(),text:$('#reply').value});$('#reply').value='';$('#left').textContent='300 characters left';},'Reply sent');
        $('#reply').oninput=()=>$('#left').textContent=(300-$('#reply').value.length)+' characters left';$('#day').oninput=preview;$('#tpl').onchange=preview;
        async function start(){let r=await fetch(base+'/v1/care/templates');if(!r.ok){base='';r=await fetch(base+'/v1/care/templates');}templates=await r.json();
          $('#tpl').innerHTML=templates.map(t=>`<option value="${esc(t.key)}">${esc(t.key.replace('campaign-','').replace('-',' '))}</option>`).join('');$('#day').value='Sat 9 Jan';preview();await refresh();setInterval(refresh,5000);}
        start();
        </script></body></html>
        """;
}
