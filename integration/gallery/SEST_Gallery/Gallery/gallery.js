'use strict';
const D=window.CATALOGUE;
const $=s=>document.querySelector(s);
const esc=s=>String(s??'').replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
const byId=Object.fromEntries(D.assets.map(a=>[a.asset_id,a]));
const titleStatus=s=>s.replaceAll('_',' ');
const modToken=m=>m.id;
const entryMods=e=>e.providers||[e.winning_source];
const mappedByAsset=Object.fromEntries(D.assets.map(a=>[a.asset_id,[...D.entries,...D.systems].filter(e=>e.asset_id===a.asset_id)]));
// The game's encyclopedia pictures (ui/profiles/<unit id>.png), counted from the
// photographs this copy of the gallery holds, so the numbers match what is installed.
const ENC=((window.ENCYCLOPEDIA&&window.ENCYCLOPEDIA.units)||[]).filter(u=>byId[u.asset_id]);
const encByUnit=Object.fromEntries(ENC.map(u=>[u.unit_id.toLowerCase(),u]));
const encByAsset={};for(const u of ENC)(encByAsset[u.asset_id]=encByAsset[u.asset_id]||[]).push(u);
const encOf=e=>encByUnit[String(e.unit_id).toLowerCase()];
const exactCount=ENC.filter(u=>u.match==='exact').length;
const usedPhotos=Object.keys(encByAsset).length;
const indexDate=new Date(D.summary.compiled+'T00:00:00').toLocaleDateString('en-GB',{day:'numeric',month:'long',year:'numeric'});
const indexMods=D.summary.installed_mods;
const matchText=u=>u.match==='exact'?'Exact-type photo':'Class photo';
let view='photos',page=0;const size=48;
const reuse=Object.entries(encByAsset).sort((a,b)=>b[1].length-a[1].length)[0]||['',[]];
$('#stats').innerHTML=[[D.assets.length,'real photographs, each counted once',`${usedPhotos.toLocaleString()} of them are encyclopedia pictures`],[exactCount,'units shown by a photo of their own type','the ship, aircraft or vehicle itself, or its exact variant'],[ENC.length-exactCount,'units shown by a photo of a related class','marked "Class photo"'],[D.entries.length,'unit and weapon records in the index',`compiled ${indexDate}`]].map(([n,l,s])=>`<div class="stat"><strong>${n.toLocaleString()}</strong><span>${l}</span>${s?`<small>${s}</small>`:''}</div>`).join('');
$('#explain').textContent=`A photograph can picture several units: every ship of a class, or every variant of an aircraft. So ${ENC.length.toLocaleString()} units in the game's encyclopedia share ${usedPhotos.toLocaleString()} photographs. ${exactCount.toLocaleString()} of them show the unit's own type; the other ${(ENC.length-exactCount).toLocaleString()} borrow a photo of a related class until one of their own is found${reuse[1].length>1?`, and the most shared photograph (${byId[reuse[0]]?.label||reuse[0]}) still stands in for ${reuse[1].length} units`:''}.`;
const categories=[...new Set([...D.assets,...D.entries,...ENC].map(x=>x.category))].sort();
$('#category').innerHTML+=[...categories].map(x=>`<option>${esc(x)}</option>`).join('');
const modTitles=new Map(D.mods.map(m=>[modToken(m),m.title]));
for(const u of ENC)if(u.mod_id&&!modTitles.has(u.mod_id))modTitles.set(u.mod_id,u.mod);
$('#mod').innerHTML+=[...modTitles].sort((a,b)=>a[1].localeCompare(b[1])).map(([id,t])=>`<option value="${esc(id)}">${esc(t)}</option>`).join('');
const input=()=>({q:$('#search').value.toLowerCase().trim(),cat:$('#category').value,mod:$('#mod').value,status:(view==='mods'||view==='systems')?'':$('#status').value});
function entryFilter(e,f){
 const enc=encOf(e);
 if(f.status==='quality'&&!['P1','P2'].includes(byId[enc?.asset_id||e.asset_id]?.quality_review?.priority))return false;
 if(f.cat&&e.category!==f.cat)return false;
 if(f.mod&&!entryMods(e).includes(f.mod))return false;
 if(f.q&&![e.label,e.unit_id,e.mod_title,e.category,e.mapping_status].join(' ').toLowerCase().includes(f.q))return false;
 if(f.status==='encyclopedia'&&!enc)return false;
 if((f.status==='exact'||f.status==='class')&&enc?.match!==f.status)return false;
 if(f.status==='mapped'&&!e.asset_id&&!enc)return false;
 if(f.status==='missing'&&(e.asset_id||enc||e.mapping_status==='non_gallery_config'))return false;
 if(f.status==='future'&&!/concept|upgrade|prototype/.test(e.mapping_status))return false;
 if(f.status==='context'&&!/context|system_reference|weapon_reference/.test(e.mapping_status))return false;
 return true;
}
function encFilter(u,f){
 const a=byId[u.asset_id];
 if(f.status==='quality'&&!['P1','P2'].includes(a.quality_review?.priority))return false;
 if(f.cat&&u.category!==f.cat)return false;
 if(f.mod&&u.mod_id!==f.mod)return false;
 if(f.q&&![u.label,u.unit_id,u.mod,a.label,a.creator].join(' ').toLowerCase().includes(f.q))return false;
 if((f.status==='exact'||f.status==='class')&&u.match!==f.status)return false;
 if(f.status==='missing'||f.status==='future'||f.status==='context')return false;
 return true;
}
function photoFilter(a,f){
 if(f.status==='quality'&&!['P1','P2'].includes(a.quality_review?.priority))return false;
 const entries=mappedByAsset[a.asset_id]||[],enc=encByAsset[a.asset_id]||[];
 if(f.cat&&a.category!==f.cat)return false;
 if(f.mod&&!entries.some(e=>entryMods(e).includes(f.mod))&&!enc.some(u=>u.mod_id===f.mod))return false;
 if(f.q&&![a.label,a.asset_id,a.creator,a.license,...entries.map(e=>e.unit_id+' '+e.mod_title),...enc.map(u=>u.unit_id+' '+u.label)].join(' ').toLowerCase().includes(f.q))return false;
 if(f.status==='missing')return false;
 if(f.status==='encyclopedia'&&!enc.length)return false;
 if((f.status==='exact'||f.status==='class')&&!enc.some(u=>u.match===f.status))return false;
 if(f.status==='future'&&!entries.some(e=>/concept|upgrade|prototype/.test(e.mapping_status))&&a.reference_type!=='prototype_reference')return false;
 if(f.status==='context'&&!entries.some(e=>/context|system_reference|weapon_reference/.test(e.mapping_status)))return false;
 return true;
}
function openPhoto(id,entryId){
 const a=byId[id];if(!a)return;
 const e=entryId?[...D.entries,...D.systems].find(e=>e.entry_id===entryId):null;
 $('#modalTitle').textContent=e?.label||a.label;
 const variants=mappedByAsset[id]||[],enc=encByAsset[id]||[];
 $('#modalContent').innerHTML=`<img class="hero" src="${esc(a.file)}" alt="${esc(a.label)}"><div class="detail"><span class="tag">${esc(a.category)} · ${a.width} × ${a.height}</span>${e?`<p><code>${esc(e.unit_id)}</code> · ${esc(titleStatus(e.mapping_status))}</p><p><strong>Mapping:</strong> ${esc(e.mapping_note)}</p>`:''}<p><strong>Screening:</strong> photo quality ${esc(a.quality_review?.quality_grade)} · subject visibility ${esc(a.quality_review?.subject_visibility_grade)} · ${esc(a.quality_review?.priority)}.</p><p>${esc(a.quality_review?.reason)}</p><p><strong>Suggested action:</strong> ${esc(a.quality_review?.replacement_brief)}</p><p><strong>Reference:</strong> ${esc(a.reference_note)}</p><p><strong>Source caption:</strong> ${esc(a.photo_description)}</p><p><strong>Creator:</strong> ${esc(a.creator)}</p><p><strong>Licence:</strong> ${esc(a.license)} · <strong>Photo date:</strong> ${esc(a.photo_date||'See source')}</p><div class="links"><a href="${esc(a.file)}" target="_blank" rel="noopener">Open clean image</a><a href="${esc(a.source_page)}" target="_blank" rel="noopener">Source & licence record</a><a href="${esc(a.license_url||a.source_page)}" target="_blank" rel="noopener">Licence terms</a></div><p class="source">${esc(a.credit_line)}<br>${esc(a.modifications)}</p><h3>Encyclopedia picture for ${enc.length} unit${enc.length===1?'':'s'}</h3><div class="variants">${enc.length?enc.map(u=>`<div class="variant"><strong>${esc(u.label)}</strong> · ${esc(matchText(u))}<br><code>${esc(u.unit_id)}</code><br><span class="source">${esc(u.mod)}</span></div>`).join(''):'No unit shows this photograph in the encyclopedia.'}</div><h3>${variants.length} unit index mappings</h3><div class="variants">${variants.length?variants.map(e=>`<div class="variant"><strong>${esc(e.label)}</strong><br><code>${esc(e.unit_id)}</code> · ${esc(titleStatus(e.mapping_status))}<br><span class="source">${esc(e.mod_title)}</span></div>`).join(''):'Additional subject reference; no matching exported unit ID was assigned.'}</div></div>`;
 $('#detail').showModal();
}
function render(){
 const f=input();let list=[];
 if(view==='photos')list=D.assets.filter(a=>photoFilter(a,f));
 if(view==='encyclopedia')list=ENC.filter(u=>encFilter(u,f));
 if(view==='units')list=D.entries.filter(e=>entryFilter(e,f));
 if(view==='systems')list=D.systems.filter(e=>entryFilter(e,f));
 if(view==='mods')list=D.mods.filter(m=>(!f.mod||modToken(m)===f.mod)&&(!f.q||[m.title,m.id].join(' ').toLowerCase().includes(f.q))&&(!f.cat||m.categories[f.cat]));
 const pages=Math.max(1,Math.ceil(list.length/size));page=Math.min(page,pages-1);const slice=list.slice(page*size,(page+1)*size);
 $('#count').textContent=`${list.length.toLocaleString()} ${view==='photos'?'photographs':view==='encyclopedia'?'units':view==='mods'?'collection mods':'records'} · page ${page+1} of ${pages}`;
 const notes={photos:'Open a photograph to read its source caption and credit, and to see the units it pictures in the encyclopedia. A class photo can stand for several variants; it does not show every upgrade or the exact game model.',encyclopedia:'Every unit whose picture in the game\'s encyclopedia is one of these photographs, shown as the game draws it with its credit. "Class photo" means the photograph shows another ship or aircraft of the same class or family.',units:`The unit index lists every unit and weapon record of the ${indexMods} Workshop mods the collection had on ${indexDate}, plus MNO. When several mods ship the same unit, each copy is listed, and the card says which copy the game loads. Mods added to the collection since are not indexed yet; the Encyclopedia tab is current.`,mods:`The ${indexMods} Workshop mods the collection had on ${indexDate}, plus MNO. Counts are per-source records and overlap across mods; the winner count is how many of a mod's records the game loads under the collection's load order.`,systems:'Weapon-mount and sensor sections from the indexed mods. Many are modes, aliases or internal systems rather than separate hardware.'};
 $('#viewnote').textContent=notes[view];
 if(!slice.length)$('#content').innerHTML='<div class="empty">No records match these filters. Reset filters or use the Unit index to inspect missing images.</div>';
 else if(view==='photos')$('#content').innerHTML='<div class="grid">'+slice.map(a=>{const n=(encByAsset[a.asset_id]||[]).length;return `<article class="card"><button class="photo" data-photo="${esc(a.asset_id)}" aria-label="View ${esc(a.label)}"><img loading="lazy" src="${esc(a.file)}" alt="${esc(a.label)}"></button><div class="body"><span class="tag">${esc(a.category)}</span><h2>${esc(a.label)}</h2><p class="enc">${n?`<strong>Encyclopedia picture for ${n} unit${n===1?'':'s'}</strong>`:'Not used in the encyclopedia'}</p><div class="badges"><span>Quality ${esc(a.quality_review?.quality_grade)} · Subject ${esc(a.quality_review?.subject_visibility_grade)} · ${esc(a.quality_review?.priority)}</span><span>${esc(a.license)}</span><span>${(mappedByAsset[a.asset_id]||[]).length} index references</span></div><p>${esc(a.reference_note)}</p><button class="open" data-photo="${esc(a.asset_id)}">Photo & units</button></div></article>`}).join('')+'</div>';
 else if(view==='encyclopedia')$('#content').innerHTML='<div class="grid">'+slice.map(u=>{const a=byId[u.asset_id];return `<article class="card"><button class="photo stripbox" data-photo="${esc(u.asset_id)}" aria-label="View the photograph of ${esc(u.label)}"><img class="strip" loading="lazy" src="../ui/profiles/${esc(u.unit_id)}.png" data-fallback="${esc(a.file)}" alt="${esc(u.label)} encyclopedia picture"></button><div class="body"><span class="tag">${esc(u.category)}</span><h2>${esc(u.label)}</h2><div class="id">${esc(u.unit_id)}</div><p class="enc"><strong>${esc(matchText(u))}</strong> · ${esc(a.label)}</p><p>${esc(u.mod)}</p><p class="source">${esc(a.creator)} · ${esc(a.license)}</p><button class="open" data-photo="${esc(u.asset_id)}">Photo & credit</button></div></article>`}).join('')+'</div>';
 else if(view==='units')$('#content').innerHTML='<div class="grid">'+slice.map(e=>{const enc=encOf(e),pid=enc?enc.asset_id:e.asset_id,img=enc?byId[enc.asset_id].file:e.image_file;return `<article class="card">${pid?`<button class="photo" data-photo="${esc(pid)}" data-entry="${esc(e.entry_id)}" aria-label="View ${esc(e.label)}"><img loading="lazy" src="${esc(img)}" alt="${esc(byId[pid].label)}"></button>`:`<div class="missing">${e.mapping_status==='photo_gap'?'Photo still needed':'Configuration / equipment record'}</div>`}<div class="body"><span class="tag">${esc(e.category)}</span><h2>${esc(e.label)}</h2><div class="id">${esc(e.unit_id)}</div>${enc?`<p class="enc"><strong>In the encyclopedia:</strong> ${esc(matchText(enc))}</p>`:''}<p><strong>${esc(titleStatus(e.mapping_status))}</strong></p><p>${esc(e.mapping_note)}</p><p>${esc(e.mod_title)}</p>${e.is_winning_copy?'<p><strong>Loaded in game</strong></p>':`<p>Overridden: the game loads ${esc(e.winning_source)}</p>`}${pid?`<button class="open" data-photo="${esc(pid)}" data-entry="${esc(e.entry_id)}">Inspect reference</button>`:''}</div></article>`}).join('')+'</div>';
 else if(view==='mods')$('#content').innerHTML='<div class="grid">'+slice.map(m=>`<article class="card"><div class="body"><span class="tag">Workshop ${esc(m.id==='MNO'?'3849057685':m.id)}</span><h2>${esc(m.title)}</h2><div class="countbar"><i style="width:${m.definition_count?Math.round(100*m.photo_mapped_definitions/m.definition_count):0}%"></i></div><p><strong>${m.photo_mapped_definitions} / ${m.definition_count}</strong> supplied definitions with photo references</p><p>${m.winning_definition_count} of these are the copy the game loads · ${m.system_count} exported system sections</p><p>${esc(m.scope_note)}</p><p>${esc(Object.entries(m.categories).map(([k,n])=>k+': '+n).join(' · '))}</p><button class="open" data-mod="${esc(modToken(m))}">Browse entries</button> <a href="${esc(m.url)}" target="_blank" rel="noopener">Workshop</a></div></article>`).join('')+'</div>';
 else $('#content').innerHTML='<div class="tablewrap"><table><thead><tr><th>Hardware reference</th><th>System ID</th><th>Type</th><th>Source mod</th><th>Image status</th></tr></thead><tbody>'+slice.map(e=>`<tr><td>${e.asset_id?`<button class="photo" style="width:100px;height:70px" data-photo="${esc(e.asset_id)}" data-entry="${esc(e.entry_id)}"><img loading="lazy" src="${esc(e.image_file)}" alt="${esc(byId[e.asset_id].label)}"></button>`:"—"}</td><td class="code">${esc(e.unit_id)}</td><td>${esc(e.system_type)}</td><td>${esc(e.mod_title)}</td><td>${esc(e.mapping_note)}</td></tr>`).join('')+'</tbody></table></div>';
 document.querySelectorAll('img[data-fallback]').forEach(img=>img.addEventListener('error',()=>{img.src=img.dataset.fallback},{once:true}));
 $('#paging').innerHTML=`<button id="prev" ${page===0?'disabled':''}>Previous</button><span>${page+1} / ${pages}</span><button id="next" ${page===pages-1?'disabled':''}>Next</button>`;
 $('#prev').onclick=()=>{page--;render();window.scrollTo({top:300,behavior:'smooth'})};$('#next').onclick=()=>{page++;render();window.scrollTo({top:300,behavior:'smooth'})};
 document.querySelectorAll('[data-photo]').forEach(b=>b.onclick=()=>openPhoto(b.dataset.photo,b.dataset.entry));
 document.querySelectorAll('[data-mod]').forEach(b=>b.onclick=()=>{$('#mod').value=b.dataset.mod;$('#search').value='';setView('units')});
}
function setView(v){view=v;page=0;document.querySelectorAll('nav button').forEach(b=>b.classList.toggle('active',b.dataset.view===v));$('#status').disabled=v==='mods'||v==='systems';render()}
document.querySelectorAll('nav button').forEach(b=>b.onclick=()=>setView(b.dataset.view));
for(const name of ['search','category','mod','status'])$('#'+name).addEventListener(name==='search'?'input':'change',()=>{page=0;render()});
$('#reset').onclick=()=>{for(const s of ['search','category','mod','status'])$('#'+s).value='';page=0;render()};
$('#close').onclick=()=>$('#detail').close();$('#detail').addEventListener('click',e=>{if(e.target===$('#detail'))$('#detail').close()});
render();
