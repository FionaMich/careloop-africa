using System.Net;
using System.Text.Json;
using CareLoop.Loops.Summary;
using CareLoop.Markets;

namespace CareLoop.Loops.Api;

/// <summary>
/// Three server-rendered pages for the AI features, in the same quiet chrome as the worklist: the patient helper
/// (/helper), the consult scribe (/scribe) and the spend ledger (/ai). One small script each, no framework, so they
/// run on the facility's oldest laptop. The pages call the JSON endpoints; they hold no state of their own.
/// </summary>
public static class AiPages
{
    public static void MapAiPages(this WebApplication app)
    {
        app.MapGet("/helper", (MarketPack pack) => Results.Content(Helper(pack), "text/html; charset=utf-8"));
        app.MapGet("/scribe", (MarketPack pack) => Results.Content(Scribe(pack), "text/html; charset=utf-8"));
        app.MapGet("/ai", (MarketPack pack, SummaryModelOptions options) => Results.Content(Ledger(pack, options), "text/html; charset=utf-8"));
    }

    private const string Css = """
        :root{--paper:#F7F1E8;--surface:#FFFFFF;--ink:#1E2340;--ink-2:#5A5F78;--ink-3:#8A8EA3;--line:rgba(30,35,64,.09);--line-2:rgba(30,35,64,.16);--clay:#A4472A;--clay-ink:#8C3A20;--clay-tint:#F6E3DA;--ochre:#C98A1E;--ochre-tint:#FBEFD2;--ok:#2F6B4F;--ok-tint:#E3EFE8;--urgent:#B3261E;--urgent-tint:#FBE3E0}
        *{box-sizing:border-box}html{background:var(--paper)}body{margin:0;background:var(--paper);color:var(--ink);font:14px/1.5 "Noto Sans",system-ui,sans-serif;-webkit-font-smoothing:antialiased;font-variant-numeric:tabular-nums}
        a{color:inherit}button,input,textarea,select{font:inherit;color:inherit}
        .serif{font-family:"Noto Serif Display","Noto Serif",Georgia,serif;font-weight:700;letter-spacing:-.01em}
        .top{height:56px;display:flex;align-items:center;gap:24px;padding:0 24px;border-bottom:1px solid var(--line);background:var(--paper);position:sticky;top:0;z-index:2}
        .brand{display:flex;align-items:center;gap:10px;font-weight:600}.brand i{width:20px;height:20px;border-radius:5px;background:var(--clay);display:inline-block}
        .top nav{display:flex;gap:4px}.top nav a{text-decoration:none;color:var(--ink-2);padding:6px 10px;border-radius:8px}.top nav a[aria-current]{color:var(--ink);background:var(--surface);box-shadow:inset 0 0 0 1px var(--line-2)}
        .top .right{margin-left:auto;display:flex;align-items:center;gap:12px;color:var(--ink-2)}.tag{border:1px solid var(--line-2);border-radius:6px;padding:2px 8px;font-size:12px;color:var(--ink-2)}
        main{padding:24px 32px 48px;max-width:1440px;margin:0 auto}
        h1{margin:0;font-size:28px;line-height:1.15}.lede{margin:6px 0 0;color:var(--ink-2);max-width:760px}
        .grid{display:grid;grid-template-columns:minmax(0,1.5fr) minmax(300px,.8fr);gap:20px;margin-top:24px;align-items:start}
        .card{background:var(--surface);border:1px solid var(--line);border-radius:14px;padding:20px}
        .card h2{margin:0 0 4px;font-size:15px;font-weight:600}.card .hint{margin:0 0 12px;color:var(--ink-2);font-size:13px}
        .seg{display:inline-flex;background:rgba(30,35,64,.05);border-radius:10px;padding:3px;gap:2px}.seg button{border:0;background:transparent;border-radius:8px;padding:6px 12px;cursor:pointer;color:var(--ink-2)}.seg button[aria-pressed=true]{background:var(--surface);color:var(--ink);box-shadow:0 1px 2px rgba(30,35,64,.08)}
        .chips{display:flex;flex-wrap:wrap;gap:8px}.chips button{border:1px solid var(--line-2);background:var(--surface);border-radius:999px;padding:6px 12px;cursor:pointer;color:var(--ink-2);font-size:13px;transition:background-color .15s ease}.chips button:hover{background:var(--clay-tint);color:var(--clay-ink);border-color:transparent}
        .btn{border:0;border-radius:10px;padding:10px 16px;background:var(--clay);color:#fff;font-weight:500;cursor:pointer;transition:background-color .15s ease}.btn:hover{background:var(--clay-ink)}.btn:disabled{background:var(--ink-3);cursor:default}
        .btn.quiet{background:transparent;color:var(--ink);box-shadow:inset 0 0 0 1px var(--line-2)}.btn.quiet:hover{background:rgba(30,35,64,.05)}
        .muted{color:var(--ink-2)}.small{font-size:12px;color:var(--ink-3)}
        .figures{display:grid;grid-template-columns:repeat(auto-fit,minmax(120px,1fr));gap:12px}.figure{padding:12px 14px;border:1px solid var(--line);border-radius:12px}.figure b{display:block;font-size:26px;font-weight:600;line-height:1.1}.figure span{font-size:12px;color:var(--ink-2)}.figure.flag{border-color:var(--urgent);background:var(--urgent-tint)}.figure.flag b{color:var(--urgent)}
        .list{margin:0;padding-left:18px;display:grid;gap:4px}
        table{width:100%;border-collapse:collapse}th{text-align:left;font-weight:500;font-size:12px;color:var(--ink-3);padding:8px 10px;border-bottom:1px solid var(--line-2)}td{padding:10px;border-bottom:1px solid var(--line);vertical-align:top}td.n,th.n{text-align:right}
        .bar{height:8px;border-radius:4px;background:var(--paper);border:1px solid var(--line);overflow:hidden}.bar i{display:block;height:100%;background:var(--ok)}
        pre{margin:0;white-space:pre-wrap;font:12px/1.5 ui-monospace,SFMono-Regular,Menlo,monospace;color:var(--ink-2)}
        details summary{cursor:pointer;color:var(--ink-2)}
        .foot{margin-top:24px;color:var(--ink-3);font-size:12px}
        """;

    private static string Top(string current, MarketPack pack) => $$"""
        <header class="top"><div class="brand"><i></i>CareLoop Africa</div>
        <nav><a href="/worklist"{{(current == "worklist" ? " aria-current=\"page\"" : "")}}>Worklist</a><a href="/helper"{{(current == "helper" ? " aria-current=\"page\"" : "")}}>Patient helper</a><a href="/scribe"{{(current == "scribe" ? " aria-current=\"page\"" : "")}}>Consult scribe</a><a href="/ai"{{(current == "ai" ? " aria-current=\"page\"" : "")}}>AI ledger</a></nav>
        <div class="right"><span>{{Enc(pack.Country)}}</span><span class="tag">Synthetic data</span></div></header>
        """;

    private const string ApiBase = "const api = ['8091','5091'].includes(location.port) ? '/v1' : '/loops/v1';";

    private static string Helper(MarketPack pack)
    {
        var languages = string.Join("", pack.Languages.Select((l, i) => $"<button type=\"button\" data-lang=\"{l}\" aria-pressed=\"{(i == 0 ? "true" : "false")}\">{Enc(pack.LanguageName(l))}</button>"));
        var starters = new Dictionary<string, string[]>
        {
            ["en"] = ["I missed my dose this morning, what do I do?", "Why does the clinic want another blood test?", "I cannot come on Tuesday, how do I change the day?", "What does a reading of 150 over 95 mean?", "I feel tired of taking medicine every day", "Who is the person who visits from the clinic?"],
            ["sw"] = ["Nimesahau dawa asubuhi, nifanye nini?", "Kwa nini kliniki inataka kipimo kingine cha damu?", "Siwezi kufika Jumanne, nabadilishaje siku?", "Ninahisi kuchoka kutumia dawa kila siku", "Nina maumivu ya kifua na sipumui vizuri"],
            ["zu"] = ["Ngikhohlwe umuthi namuhla ekuseni, ngenzenjani?", "Kungani umtholampilo ufuna olunye uhlolo lwegazi?", "Angikwazi ukuza ngoLwesibili, ngishintsha kanjani usuku?"],
            ["ha"] = ["Na manta da magani da safe, me zan yi?", "Me yasa asibiti ke son wani gwajin jini?", "Ba zan iya zuwa ranar Talata ba, yaya zan canza rana?"],
            ["yo"] = ["Mo gbàgbé oògùn mi lówùúrọ̀ yìí, kí ni kí n ṣe?", "Kí ló dé tí ilé ìwòsàn fẹ́ àyẹ̀wò ẹ̀jẹ̀ mìíràn?", "Mi ò lè wá ní ọjọ́ Tuesday, báwo ni mo ṣe lè yí ọjọ́ padà?"],
            ["pcm"] = ["I forget my medicine dis morning, wetin I go do?", "Why clinic wan do another blood test?", "I no fit come Tuesday, how I go change di day?"],
            ["xh"] = ["Ndilibele iyeza kusasa, ndenze ntoni?", "Kutheni ikliniki ifuna olunye uvavanyo lwegazi?", "Andikwazi ukuza ngoLwesibini, ndilutshintsha njani usuku?"],
            ["af"] = ["Ek het my medisyne vanoggend vergeet, wat moet ek doen?", "Hoekom wil die kliniek nog 'n bloedtoets doen?", "Ek kan nie Dinsdag kom nie, hoe verander ek die dag?"],
            ["st"] = ["Ke lebetse moriana hoseng, ke etse jwang?", "Hobaneng tleliniki e batla teko e nngwe ya madi?", "Nke ke kgone ho tla ka Labobedi, ke fetola letsatsi jwang?"],
            ["ig"] = ["Echefuru m ọgwụ m n'ụtụtụ a, gịnị ka m ga-eme?", "Gịnị mere ụlọọgwụ ji chọọ nyocha ọbara ọzọ?", "Enweghị m ike ịbịa Tuesday, kedu ka m ga-esi gbanwee ụbọchị?"],
        };
        var startersJson = JsonSerializer.Serialize(starters);
        return $$"""
            <!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Patient helper</title><style>{{Css}}
            .chat{display:flex;flex-direction:column;gap:12px;min-height:360px;max-height:56vh;overflow:auto;padding:4px 2px}
            .msg{max-width:78%;padding:12px 14px;border-radius:14px;line-height:1.5}.msg.me{align-self:flex-end;background:var(--ink);color:#fff;border-bottom-right-radius:4px}.msg.bot{align-self:flex-start;background:var(--paper);border:1px solid var(--line);border-bottom-left-radius:4px}
            .msg.emergency{background:var(--urgent-tint);border:1px solid var(--urgent);color:var(--ink)}.msg.emergency b{display:block;font-size:34px;line-height:1.1;color:var(--urgent);margin:4px 0 6px;font-variant-numeric:tabular-nums}
            .msg .meta{margin-top:8px;font-size:12px;color:var(--ink-3)}.msg.me .meta{color:rgba(255,255,255,.6)}.cite{display:inline-block;border:1px solid var(--line-2);border-radius:6px;padding:0 6px;font-size:11px;margin-right:4px;color:var(--ink-2)}
            form{display:flex;gap:8px;margin-top:12px}form input{flex:1;border:1px solid var(--line-2);border-radius:10px;padding:10px 12px;background:var(--surface)}form input:focus{outline:2px solid var(--clay);outline-offset:1px;border-color:transparent}
            .passage{padding:10px 0;border-top:1px solid var(--line)}.passage:first-of-type{border-top:0}.passage b{font-weight:600}.passage p{margin:4px 0 0;color:var(--ink-2);font-size:13px}.passage .src{font-size:12px;color:var(--ink-3)}
            </style></head><body>{{Top("helper", pack)}}<main>
            <h1 class="serif">Ask your clinic</h1><p class="lede">Answers come only from the clinic's own patient guide, in your language, and always point back to a person. A danger sign skips the helper and shows the emergency number at once.</p>
            <div class="grid"><section class="card">
              <div style="display:flex;justify-content:space-between;align-items:center;gap:12px;flex-wrap:wrap"><div class="seg" id="langs">{{languages}}</div><span class="small" id="status">Ready</span></div>
              <div class="chips" id="starters" style="margin:14px 0 10px"></div>
              <div class="chat" id="chat" aria-live="polite"></div>
              <form id="ask"><input id="q" maxlength="500" autocomplete="off" placeholder="Type a question" aria-label="Your question"><button class="btn" type="submit">Ask</button></form>
              <p class="small" style="margin:10px 0 0">Nothing you type is stored. The clinic sees only that a question was asked, in which language, and what it cost.</p>
            </section>
            <aside style="display:grid;gap:16px">
              <section class="card"><h2>What the answer was built from</h2><p class="hint">The guide passages found for the last question. The helper may quote these and nothing else.</p><div id="passages" class="muted">No question yet.</div></section>
              <section class="card"><h2>What it will never do</h2><ul class="list muted"><li>Name a condition, a medicine or a result</li><li>Give a dose, or say start, stop or change</li><li>Answer a danger sign with anything but the emergency number</li><li>Store the question or the answer</li></ul></section>
              <section class="card"><h2>Today's spend</h2><div class="bar"><i id="spendbar" style="width:0%"></i></div><p class="small" id="spend" style="margin:8px 0 0">Loading the ledger.</p></section>
            </aside></div>
            <p class="foot">Synthetic data. The patient guide passages are demo material a clinician must review before any real use.</p></main>
            <script>
            {{ApiBase}}
            const starters = {{startersJson}};
            let lang = document.querySelector('#langs button[aria-pressed=true]').dataset.lang;
            const chat = document.getElementById('chat'), q = document.getElementById('q'), status = document.getElementById('status');
            function renderStarters(){ const box = document.getElementById('starters'); box.innerHTML=''; (starters[lang]||starters.en).forEach(s=>{ const b=document.createElement('button'); b.type='button'; b.textContent=s; b.onclick=()=>{ q.value=s; ask(); }; box.appendChild(b); }); }
            document.querySelectorAll('#langs button').forEach(b=>b.onclick=()=>{ document.querySelectorAll('#langs button').forEach(x=>x.setAttribute('aria-pressed','false')); b.setAttribute('aria-pressed','true'); lang=b.dataset.lang; renderStarters(); });
            renderStarters();
            function bubble(cls, html){ const d=document.createElement('div'); d.className='msg '+cls; d.innerHTML=html; chat.appendChild(d); chat.scrollTop=chat.scrollHeight; return d; }
            const esc = s => s.replace(/[&<>"]/g, c => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;'}[c]));
            async function ask(){ const text=q.value.trim(); if(!text) return; q.value=''; bubble('me', esc(text)); status.textContent='Asking'; const started=performance.now();
              try{ const r=await fetch(api+'/helper/ask',{method:'POST',headers:{'content-type':'application/json'},body:JSON.stringify({question:text,language:lang})}); const a=await r.json();
                if(a.emergency){ const n=a.answer.match(/\d[\d ]*\d|\d+/); bubble('bot emergency', '<span class="small">Emergency</span><b>'+esc(n?n[0]:'')+'</b>'+esc(a.answer)); }
                else { const cites=(a.cited||[]).map(c=>'<span class="cite">'+esc(c)+'</span>').join(''); bubble('bot', esc(a.answer)+'<div class="meta">'+cites+(a.kind==='answered'?esc(a.model)+' · '+a.latencyMs+' ms':'from the clinic, no model')+(a.seeClinic?' · ask the clinic':'')+'</div>'); }
                const box=document.getElementById('passages'); box.innerHTML = a.passages.length ? a.passages.map(p=>'<div class="passage"><b>['+esc(p.token)+'] '+esc(p.title)+'</b><p>'+esc(p.text)+'</p><span class="src">'+esc(p.source)+'</span></div>').join('') : '<span class="muted">'+(a.emergency?'A danger sign was matched by the rules, so no passage was read and no model was called.':'No passage matched, so the helper gave its fallback.')+'</span>';
                status.textContent='Answered in '+Math.round(performance.now()-started)+' ms'; spend();
              }catch(e){ bubble('bot', 'The helper is not reachable right now. Please ask the clinic.'); status.textContent='Not reachable'; } }
            document.getElementById('ask').onsubmit=e=>{ e.preventDefault(); ask(); };
            async function spend(){ try{ const u=await (await fetch(api+'/ai/usage')).json(); const pct=Math.min(100, u.spentTodayUsd/u.dailyCapUsd*100); document.getElementById('spendbar').style.width=pct+'%'; document.getElementById('spendbar').style.background = pct>80?'var(--urgent)':pct>50?'var(--ochre)':'var(--ok)'; const h=(u.today.find(r=>r.useCase==='patient-helper')||{calls:0,costUsd:0}); document.getElementById('spend').textContent='$'+u.spentTodayUsd.toFixed(4)+' of $'+u.dailyCapUsd.toFixed(2)+' today across every AI feature; the helper: '+h.calls+' calls, $'+h.costUsd.toFixed(4); }catch(e){} }
            spend();
            </script></body></html>
            """;
    }

    private static string Scribe(MarketPack pack)
    {
        var samples = new[]
        {
            ("en", "Forty two year old woman seen today for review. She reports headaches for about two weeks, worse in the mornings, and some dizziness when she stands. No chest pain, no trouble breathing. Blood pressure one eighty two over one hundred and twelve, repeated after five minutes one seventy eight over one ten. Pulse 88. Weight 74 kilos. Temperature 36.8. She says she ran out of her tablets ten days ago because she could not travel. Plan: clinician to see her today, repeat blood pressure after rest, refill arranged, salt reduction discussed, review in seven days."),
            ("sw", "Mama wa miaka hamsini na tano amekuja kwa ukaguzi. Analalamika kiu na kukojoa mara nyingi kwa wiki tatu. Sukari ya damu 14.2. Shinikizo la damu 138 kwa 86. Uzito kilo 81. Hana homa, joto 36.6. Ameshauriwa kupunguza vinywaji vyenye sukari na kurudi baada ya siku kumi na nne kwa kipimo kingine."),
            ("en", "Young man, cough three weeks, night sweats, lost some weight. Temperature 38.4. Weight 58 kilos, was 63 at the last visit. Blood pressure 118 over 76. Pulse 96. Sputum sent. Plan: results in three days, come back then, phone if worse."),
        };
        samples = samples.Where(s => pack.Languages.Contains(s.Item1)).ToArray();
        var sampleButtons = string.Join("", samples.Select((s, i) => $"<button type=\"button\" data-i=\"{i}\">{Enc(pack.LanguageName(s.Item1))} {i + 1}</button>"));
        var dictation = string.Join("", pack.Languages.Select(l => $"<option value=\"{l}-{pack.Code.ToUpperInvariant()}\">{Enc(pack.LanguageName(l))}</option>"));
        var samplesJson = JsonSerializer.Serialize(samples.Select(s => s.Item2));
        return $$"""
            <!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Consult scribe</title><style>{{Css}}
            textarea{width:100%;min-height:220px;border:1px solid var(--line-2);border-radius:12px;padding:12px 14px;background:var(--surface);resize:vertical;line-height:1.55}textarea:focus{outline:2px solid var(--clay);outline-offset:1px;border-color:transparent}
            .row{display:flex;gap:8px;align-items:center;flex-wrap:wrap;margin-top:12px}.mic[aria-pressed=true]{background:var(--urgent)}
            .note h3{margin:16px 0 6px;font-size:13px;font-weight:600;color:var(--ink-2)}.dropped{background:var(--ochre-tint);border-radius:10px;padding:10px 12px;font-size:13px}.flags{background:var(--urgent-tint);border-radius:10px;padding:10px 12px;font-size:13px}
            .obs td:first-child{font-family:ui-monospace,SFMono-Regular,Menlo,monospace;font-size:12px;color:var(--ink-2)}
            </style></head><body>{{Top("scribe", pack)}}<main>
            <h1 class="serif">Consult scribe</h1><p class="lede">Say or type what happened in the visit. The scribe structures it, checks every number against your words, flags vitals by the clinic's own rules, and prepares the observations for OpenMRS. A clinician approves before anything is written.</p>
            <div class="grid"><section class="card">
              <h2>The visit, in your words</h2><p class="hint">Dictation uses the browser's speech recognition where it exists; otherwise type. Nothing here is stored.</p>
              <div class="chips" id="samples">{{sampleButtons}}</div>
              <textarea id="text" style="margin-top:12px" maxlength="4000" placeholder="For example: Forty two year old woman, headaches two weeks, blood pressure 182 over 112 ..." aria-label="The visit in your words"></textarea>
              <div class="row"><button class="btn quiet mic" id="mic" type="button" aria-pressed="false">Dictate</button><select id="lang" aria-label="Dictation language" style="border:1px solid var(--line-2);border-radius:10px;padding:8px 10px;background:var(--surface)">{{dictation}}</select><span style="flex:1"></span><button class="btn" id="draft" type="button">Draft the note</button></div>
              <p class="small" id="status" style="margin:10px 0 0">Ready</p>
            </section>
            <aside class="card note" id="note"><h2>Structured note</h2><p class="hint">Appears here with every number traced to the text.</p><p class="muted">No draft yet.</p></aside></div>
            <p class="foot">Synthetic data. Observations are drafted as FHIR R4 with LOINC codes and marked preliminary; the write to OpenMRS happens only after a clinician's approval, through the integration service, in a later step.</p></main>
            <script>
            {{ApiBase}}
            const samples = {{samplesJson}}; const text=document.getElementById('text'), status=document.getElementById('status'), note=document.getElementById('note');
            document.querySelectorAll('#samples button').forEach(b=>b.onclick=()=>{ text.value=samples[+b.dataset.i]; });
            const esc = s => String(s).replace(/[&<>"]/g, c => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;'}[c]));
            const SR = window.SpeechRecognition || window.webkitSpeechRecognition; let rec=null; const mic=document.getElementById('mic');
            if(!SR){ mic.disabled=true; mic.textContent='No dictation in this browser'; }
            mic.onclick=()=>{ if(rec){ rec.stop(); return; } rec=new SR(); rec.lang=document.getElementById('lang').value; rec.continuous=true; rec.interimResults=false; rec.onresult=e=>{ for(const r of e.results) if(r.isFinal) text.value=(text.value+' '+r[0].transcript).trim(); }; rec.onend=()=>{ rec=null; mic.setAttribute('aria-pressed','false'); mic.textContent='Dictate'; }; rec.start(); mic.setAttribute('aria-pressed','true'); mic.textContent='Listening, press to stop'; };
            const fig=(label,v,unit,flag)=> v==null?'':'<div class="figure'+(flag?' flag':'')+'"><b>'+esc(v)+'</b><span>'+esc(label)+(unit?' · '+unit:'')+'</span></div>';
            document.getElementById('draft').onclick=async()=>{ const t=text.value.trim(); if(t.length<10){ status.textContent='Say or type a little more first'; return; } status.textContent='Drafting'; const started=performance.now();
              try{ const r=await fetch(api+'/scribe/draft',{method:'POST',headers:{'content-type':'application/json'},body:JSON.stringify({text:t})}); if(!r.ok){ status.textContent = r.status===429?'The daily AI budget is used up; type the note today':'The scribe is not available ('+r.status+')'; return; } const d=await r.json(); const n=d.note, v=n.vitals; const bpFlag=n.flags.some(f=>f.startsWith('Blood pressure')), gFlag=n.flags.some(f=>f.startsWith('Glucose')), tFlag=n.flags.some(f=>f.startsWith('High fever'));
                note.innerHTML='<h2>Structured note</h2><p class="hint">'+esc(d.model)+' · '+d.latencyMs+' ms · every number below appears in your text</p>'
                 +'<div class="figures">'+fig('Systolic',v.systolic,'mmHg',bpFlag)+fig('Diastolic',v.diastolic,'mmHg',bpFlag)+fig('Pulse',v.pulse,'/min',false)+fig('Temperature',v.temperature_c,'°C',tFlag)+fig('Weight',v.weight_kg,'kg',false)+fig('Glucose',v.glucose_mmol,'mmol/L',gFlag)+'</div>'
                 +(n.flags.length?'<h3>Flagged by the clinic\'s rules, not by the model</h3><div class="flags">'+n.flags.map(esc).join('<br>')+'</div>':'')
                 +'<h3>Complaints</h3><ul class="list">'+n.complaints.map(c=>'<li>'+esc(c)+'</li>').join('')+'</ul>'+(n.duration?'<p class="muted">Duration: '+esc(n.duration)+'</p>':'')
                 +(n.findings.length?'<h3>Findings</h3><ul class="list">'+n.findings.map(c=>'<li>'+esc(c)+'</li>').join('')+'</ul>':'')
                 +'<h3>Plan</h3><ul class="list">'+n.plan.map(c=>'<li>'+esc(c)+'</li>').join('')+'</ul>'+(n.followUpDays!=null?'<p class="muted">Follow up in '+n.followUpDays+' days</p>':'')
                 +(n.dropped.length?'<h3>Left out because it is not in your text</h3><div class="dropped">'+n.dropped.map(esc).join('<br>')+'</div>':'')
                 +'<h3>Observations for OpenMRS (FHIR R4, preliminary)</h3><table class="obs"><tr><th>LOINC</th><th>Observation</th><th class="n">Value</th></tr>'+n.observations.map(o=>'<tr><td>'+esc(o.loinc)+'</td><td>'+esc(o.display)+'</td><td class="n">'+esc(o.value)+' '+esc(o.unit)+'</td></tr>').join('')+'</table>'
                 +'<details style="margin-top:12px"><summary>The bundle as it would be sent</summary><pre>'+esc(JSON.stringify(d.fhirBundle,null,2))+'</pre></details>'
                 +'<div class="row"><button class="btn" type="button" id="copy">Copy the bundle</button><span class="small">Approval and the write to OpenMRS are the clinician\'s step, not the scribe\'s.</span></div>';
                document.getElementById('copy').onclick=()=>navigator.clipboard.writeText(JSON.stringify(d.fhirBundle,null,2));
                status.textContent='Drafted in '+Math.round(performance.now()-started)+' ms';
              }catch(e){ status.textContent='The scribe is not reachable'; } };
            </script></body></html>
            """;
    }

    private static string Ledger(MarketPack pack, SummaryModelOptions options)
    {
        var prices = string.Join("", AiCosts.PerMillionTokens.Select(p => $"<tr><td>{Enc(p.Key)}</td><td class=\"n\">${p.Value.Input:0.00}</td><td class=\"n\">${p.Value.Output:0.00}</td></tr>"));
        var roles = new (string Role, string Model)[] { ("loop-summary", options.LoopSummary), ("stall-review", options.StallReview), ("patient-helper", options.PatientHelper), ("consult-scribe", options.ConsultScribe), ("discretion-red-team", options.RedTeam + " then " + options.RedTeamStrong) };
        var roleRows = string.Join("", roles.Select(r => $"<tr><td>{Enc(r.Role)}</td><td>{Enc(r.Model)}</td></tr>"));
        return $$"""
            <!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>AI ledger</title><style>{{Css}}
            .big{font-size:44px;font-weight:600;line-height:1;letter-spacing:-.01em}.ok{color:var(--ok)}.warn{color:var(--ochre)}.bad{color:var(--urgent)}
            .dec{display:inline-block;border:1px solid var(--line-2);border-radius:6px;padding:0 6px;font-size:11px;margin:0 4px 2px 0;color:var(--ink-2)}
            </style></head><body>{{Top("ai", pack)}}<main>
            <h1 class="serif">AI ledger</h1><p class="lede">Every model call this service makes lands here with its tokens, its cost at the published rate, its latency and what was decided with it. The day's spend is capped; over the cap, every AI feature serves its fallback and the worklist never notices.</p>
            <div class="grid" style="grid-template-columns:minmax(0,1fr) minmax(320px,.9fr)"><div style="display:grid;gap:20px">
              <section class="card"><h2>Today, UTC</h2><p class="hint">Against the daily cap of ${{options.DailyBudgetUsd:0.00}} (Model:DailyBudgetUsd)</p><div class="big" id="today">…</div><div class="bar" style="margin:14px 0 6px"><i id="bar" style="width:0%"></i></div><p class="small" id="todaynote"></p>
                <table id="todaytable" style="margin-top:12px"><tr><th>Use case</th><th>Model</th><th class="n">Calls</th><th class="n">In</th><th class="n">Out</th><th class="n">Cost</th><th class="n">p50</th><th class="n">p95</th><th>Decisions</th></tr></table></section>
              <section class="card"><h2>All time</h2><p class="hint">Since the ledger began. Approvals and discards are rows too, with no tokens.</p><div class="big" id="alltime" style="font-size:28px">…</div><table id="alltable" style="margin-top:12px"><tr><th>Use case</th><th>Model</th><th class="n">Calls</th><th class="n">In</th><th class="n">Out</th><th class="n">Cost</th><th class="n">p50</th><th class="n">p95</th><th>Decisions</th></tr></table></section>
              <section class="card"><h2>Stall reviews waiting for a clinician</h2><p class="hint">Claude read each escalated loop's step history and drafted why it stalled and one allow-listed next step. Nothing happens until a person approves or discards it; approving records the decision, it does not act.</p>
                <table id="stalltable" style="margin-top:12px"><tr><th>Loop</th><th>Stalled at</th><th>Why</th><th>Proposed</th><th>Rule</th><th></th></tr></table><p class="small" id="stallnote" style="margin-top:8px"></p></section>
            </div><aside style="display:grid;gap:16px">
              <section class="card"><h2>Which model does what</h2><table>{{roleRows}}</table></section>
              <section class="card"><h2>Rates used, US dollars per million tokens</h2><p class="hint">Anthropic first-party, 3 November 2026. Unknown models are priced at the Opus rate.</p><table><tr><th>Model</th><th class="n">Input</th><th class="n">Output</th></tr>{{prices}}</table></section>
              <section class="card"><h2>When the cap is reached</h2><ul class="list muted"><li>Summaries show the plain loop list</li><li>The helper answers "ask your clinic"</li><li>The scribe asks for a typed note</li><li>Stall reviews stop and resume tomorrow</li><li>Log line: "AI daily budget reached", runbook ai-budget-reached</li></ul></section>
            </aside></div>
            <p class="foot">No prompt or answer is ever stored or shown here: tokens, cost, latency and decisions only.</p></main>
            <script>
            {{ApiBase}}
            const esc = s => String(s).replace(/[&<>"]/g, c => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;'}[c]));
            const money = v => '$'+Number(v).toFixed(4); const int = v => Number(v).toLocaleString('en');
            function rows(table, list){ list.forEach(r=>{ const tr=document.createElement('tr'); tr.innerHTML='<td>'+esc(r.useCase)+'</td><td>'+esc(r.model)+'</td><td class="n">'+int(r.calls)+'</td><td class="n">'+int(r.inputTokens)+'</td><td class="n">'+int(r.outputTokens)+'</td><td class="n">'+money(r.costUsd)+'</td><td class="n">'+(r.p50LatencyMs||'')+'</td><td class="n">'+(r.p95LatencyMs||'')+'</td><td>'+Object.entries(r.decisions).map(([k,v])=>'<span class="dec">'+esc(k)+' '+v+'</span>').join('')+'</td>'; table.appendChild(tr); }); if(!list.length){ const tr=document.createElement('tr'); tr.innerHTML='<td colspan="9" class="muted">No calls yet.</td>'; table.appendChild(tr);} }
            (async()=>{ const u=await (await fetch(api+'/ai/usage')).json(); const pct=Math.min(100,u.spentTodayUsd/u.dailyCapUsd*100); const t=document.getElementById('today'); t.textContent=money(u.spentTodayUsd); t.className='big '+(pct>80?'bad':pct>50?'warn':'ok'); const bar=document.getElementById('bar'); bar.style.width=pct+'%'; bar.style.background=pct>80?'var(--urgent)':pct>50?'var(--ochre)':'var(--ok)'; document.getElementById('todaynote').textContent=pct.toFixed(1)+'% of the cap, '+int(u.today.reduce((n,r)=>n+r.calls,0))+' rows today, refreshed '+new Date(u.at).toLocaleTimeString(); document.getElementById('alltime').textContent=money(u.spentAllTimeUsd)+' over '+int(u.allTime.reduce((n,r)=>n+r.inputTokens+r.outputTokens,0))+' tokens'; rows(document.getElementById('todaytable'), u.today); rows(document.getElementById('alltable'), u.allTime); })();
            const stallTable=document.getElementById('stalltable');
            async function decide(id, what){ await fetch(api+'/stall-reviews/'+id+'/'+what,{method:'POST',headers:{'content-type':'application/json'},body:JSON.stringify({by:'clinician on duty'})}); await stalls(); }
            async function stalls(){ const list=await (await fetch(api+'/stall-reviews?status=Draft&take=8')).json(); [...stallTable.querySelectorAll('tr')].slice(1).forEach(r=>r.remove()); list.forEach(r=>{ const tr=document.createElement('tr'); tr.innerHTML='<td class="mono">'+esc(String(r.loopId).slice(0,8))+'</td><td>S'+r.stalledAtStep+' '+esc(r.stalledAtWhat||'')+'</td><td>'+esc(r.why)+'</td><td><span class="dec">'+esc(r.proposedAction)+'</span></td><td>'+(r.ruleKey?esc(r.ruleKey)+' '+r.ruleCurrentValue+' to '+r.ruleProposedValue:'no change')+'</td><td class="n"><button class="btn quiet" data-a="approve">Approve</button> <button class="btn quiet" data-a="discard">Discard</button></td>'; tr.querySelectorAll('button').forEach(b=>b.onclick=()=>decide(r.id,b.dataset.a)); stallTable.appendChild(tr); }); document.getElementById('stallnote').textContent=list.length? list.length+' shown, newest first; the model is '+esc(list[0].model) : 'No drafts waiting'; }
            stalls();
            </script></body></html>
            """;
    }

    private static string Enc(string s) => WebUtility.HtmlEncode(s);
}
