#!/usr/bin/env python3
"""Generate docs/index.html (blog-style mod gallery) from the mod folders in this repo.
Usage: python docs/build_gallery.py   (run from anywhere)"""
import os, re, html, datetime
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))

MODS = [
 dict(dir="AbyssalCantor", video="video/abyssalcantor-gameplay.mp4", vcap="실제 게임 캡처: 스킬 5종 → 궁극기 컷인 (약 55초, 소리 없음. 스킬 이펙트는 실시간 재생이라 빠른 틱으로 돌린 캡처에서는 겹쳐 보임)", img="img/abyssalcantor.png", sheet="img/abyssalcantor-sheet.png", date="2026-12-22",
      tags=["오리지널", "RimWorld 1.7", "Harmony", "한국어/English"],
      title="Nerida Vael — Abyssal Cantor",
      lead="EclipseWarden의 다음 단계. 심해 테마 오리지널 캐릭터에 조류 게이지, 프레임 애니메이션 이펙트, 36프레임 애니메이션 컷인을 더했습니다.",
      points=["조류(Tide) 게이지 0~100: 타격·스킬로 차오르고 스킬이 소모, 궁극기는 가득 차야 발동 (UI 게이지 + 비용 툴팁)",
              "스킬 6종: 역류 돌진 · 조수의 창 · 수압의 장막 · 균열 연쇄 · 소용돌이(끌어당김) · 심연 강하(해일 4갈래)",
              "프레임 플립북 이펙트 7종 71프레임 + 컷인 36프레임 (모두 코드로 직접 렌더링한 절차적 아트)",
              "물 테마 사운드 16종을 numpy로 합성, 장비·아이콘·타일도 스크립트로 생성",
              "진행 중인 스킬 연출을 세이브에 저장 (EclipseWarden 구조 계승)"],
      note="스킬 시전·조류 소모·XML/로드 오류 없음은 실제 게임에서 확인했습니다. 컷인 진행 중 렌더링과 영상은 캡처로 확인했고, 사운드 재생과 세이브/로드는 이번 버전에서 검증하지 않았습니다. 스킬 아이콘·장비 그림은 절차적으로 그린 단순한 그림입니다."),
 dict(dir="EclipseWarden", video="video/eclipsewarden-gameplay.mp4", vcap="실제 게임 캡처: 태양 플레어 → 개기일식 궁극기 (7초)", img="img/eclipsewarden.png", sheet="img/eclipsewarden-sheet.png", date="2026-12-22",
      tags=["오리지널", "RimWorld 1.7", "Harmony", "한국어/English"],
      title="Vesperine — Eclipse Warden",
      lead="개기일식을 테마로 한 완전 오리지널 캐릭터 모드. 사브르·망토·관과 6개의 스킬, 일식 표식 시스템을 담았습니다.",
      points=["스킬 6종: 그림자 걸음 · 코로나 난무 · 개기 장막 · 반영 연쇄 · 태양 플레어 · 개기일식(궁극기)",
              "일식 표식 3단계 — 표식이 쌓일수록 받는 피해가 증가하고, 반영 연쇄가 표식을 소모해 추가 피해",
              "VFX 13종(AI 생성 + 코드로 그린 초승달), 사운드 14종(파이썬으로 직접 합성), 컷인 배너",
              "진행 중인 스킬 연출을 세이브에 저장하도록 구현 (시퀀스 직렬화, 게임 내 미검증)",
              "ComfyUI + 자체 '림모드' 도구로 에셋을 일괄 생성"],
      note="게임 내 실행 검증은 아직 하지 못했습니다(빌드·XML 검증만 통과)."),
 dict(dir="AcheronMod", video="video/acheron-gameplay.mp4", vcap="실제 게임 캡처: 궁극기 전체 연출 (약 1분, 소리 없음)", img="img/acheron.png", sheet=None, date=None,
      tags=["팬 모드(비상업)", "RimWorld 1.6 / 1.7", "Harmony", "한국어 README"],
      title="Acheron's Blade and Coat (HSR fan mod)",
      lead="붕괴: 스타레일의 아케론을 모티브로 한 비상업 팬 모드. 태도와 의상, 발도/납도, 아라사카 중첩, 연출형 궁극기를 구현했습니다.",
      points=["태도(무기)와 코트·의상·머리카락 세트, 발도/납도 버튼과 칼집 표시",
              "아라사카 중첩(최대 9) 기반 스킬: 팔뢰일섬 · 사위승천 · 특수 추가 공격 · 궁극기",
              "컷인, 시간 정지, 흑백 연출, 블랙홀/크레이터 이펙트 등 약 28개 소스 파일의 연출 코드",
              "이 레포에는 코드·Defs·현지화만 포함됩니다 (영상·텍스처·사운드는 비공개)"],
      note="Honkai: Star Rail 및 Acheron은 HoYoverse의 소유이며, 이 모드는 공식과 무관합니다."),
]

def stats(d):
    loc = cs = classes = png = snd = xml = 0; harmony = False; langs = set()
    for dp, dn, fn in os.walk(os.path.join(ROOT, d)):
        for f in fn:
            p = os.path.join(dp, f); fl = f.lower()
            if fl.endswith(".cs"):
                cs += 1; t = open(p, encoding="utf-8", errors="ignore").read(); loc += t.count("\n") + 1
                classes += len(re.findall(r"^\s*(?:public |internal )?(?:static |sealed |abstract |partial )*class \w+", t, re.M)); harmony |= "HarmonyLib" in t
            elif fl.endswith(".png"): png += 1
            elif fl.endswith((".wav", ".ogg")): snd += 1
            elif fl.endswith(".xml"):
                xml += 1; m = re.search(r"[\\/]Languages[\\/]([^\\/]+)", p)
                if m: langs.add(m.group(1))
    return dict(loc=loc, cs=cs, classes=classes, png=png, snd=snd, xml=xml, harmony=harmony, langs=sorted(langs))

def about(d):
    t = open(os.path.join(ROOT, d, "About", "About.xml"), encoding="utf-8").read()
    g = lambda k: (re.search(rf"<{k}>(.*?)</{k}>", t, re.S) or [None, ""])[1].strip()
    return dict(name=g("name"), author=g("author"), pid=g("packageId"), ver=g("modVersion"))

posts = []
for m in MODS:
    s, a = stats(m["dir"]), about(m["dir"])
    date = m["date"] or datetime.date.fromtimestamp(os.path.getmtime(os.path.join(ROOT, m["dir"], "About", "About.xml"))).isoformat()
    chips = [("C# 코드", f'{s["loc"]:,}줄 / {s["cs"]}파일'), ("클래스", str(s["classes"])), ("Defs XML", str(s["xml"]))]
    if s["png"]: chips.append(("이미지", f'{s["png"]}장'))
    if s["snd"]: chips.append(("사운드", f'{s["snd"]}개'))
    chips.append(("Harmony", "사용" if s["harmony"] else "미사용"))
    if s["langs"]: chips.append(("언어", ", ".join(s["langs"])))
    e = html.escape
    posts.append(f'''<article class="post" id="{e(m["dir"].lower())}">
  <div class="meta"><time datetime="{date}">{date}</time>{"".join(f'<span class="tag">{e(t)}</span>' for t in m["tags"])}</div>
  <h2>{e(m["title"])}</h2>
  <img class="hero" src="{m["img"]}" alt="{e(m["title"])} 미리보기" loading="lazy">
  <p class="lead">{e(m["lead"])}</p>
  <ul>{"".join(f"<li>{e(p)}</li>" for p in m["points"])}</ul>
  {f'<video class="hero" controls preload="metadata" muted playsinline src="{m["video"]}"></video><p class="cap">{m["vcap"]}</p>' if m.get("video") else ""}
  {f'<img class="sheet" src="{m["sheet"]}" alt="에셋 미리보기 시트" loading="lazy"><p class="cap">생성한 텍스처 미리보기 시트</p>' if m["sheet"] else ""}
  <div class="chips">{"".join(f'<span class="chip"><b>{e(k)}</b>{e(v)}</span>' for k, v in chips)}</div>
  <p class="note">{e(m["note"])}</p>
  <p class="links"><a href="https://github.com/laseraugawm/rimworld-mods/tree/main/{e(m["dir"])}">소스 보기 →</a> <span class="pid">{e(a["pid"])} · v{e(a["ver"])}</span></p>
</article>''')

page = f'''<!doctype html>
<html lang="ko"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>RimWorld Mods — 모드 갤러리</title>
<meta name="description" content="laseraugawm의 RimWorld 모드 모음">
<style>
:root{{--bg:#0e1016;--card:#151925;--line:#252b3b;--text:#e6e9f2;--mute:#8e98b0;--acc:#f5b53d}}
*{{box-sizing:border-box}}body{{margin:0;background:var(--bg);color:var(--text);font:16px/1.75 -apple-system,"Segoe UI","Malgun Gothic",sans-serif}}
header{{max-width:760px;margin:0 auto;padding:56px 20px 18px}}header h1{{margin:0 0 6px;font-size:30px;letter-spacing:-.5px}}header p{{margin:0;color:var(--mute)}}
nav{{max-width:760px;margin:0 auto;padding:0 20px 8px;display:flex;gap:14px;flex-wrap:wrap;font-size:14px}}nav a{{color:var(--acc);text-decoration:none}}
main{{max-width:760px;margin:0 auto;padding:10px 20px 80px;display:flex;flex-direction:column;gap:26px}}
.post{{background:var(--card);border:1px solid var(--line);border-radius:16px;padding:26px 26px 22px}}
.meta{{display:flex;gap:8px;flex-wrap:wrap;align-items:center;font-size:13px;color:var(--mute)}}.tag{{border:1px solid var(--line);border-radius:999px;padding:1px 10px;font-size:12px}}
.post h2{{margin:10px 0 14px;font-size:24px;letter-spacing:-.3px}}
.hero{{width:100%;border-radius:12px;border:1px solid var(--line);display:block}}.sheet{{width:100%;border-radius:10px;border:1px solid var(--line);margin-top:14px;display:block}}.cap{{margin:6px 0 0;font-size:12.5px;color:var(--mute);text-align:center}}
.lead{{font-size:17px;margin:16px 0 8px}}ul{{margin:8px 0 14px;padding-left:20px;color:#cfd5e6}}li{{margin:4px 0}}
.chips{{display:flex;flex-wrap:wrap;gap:8px;margin:14px 0 6px}}.chip{{background:#0f1320;border:1px solid var(--line);border-radius:10px;padding:5px 11px;font-size:12.5px;color:var(--mute)}}.chip b{{color:var(--text);margin-right:7px;font-weight:600}}
.note{{font-size:13px;color:var(--mute);margin:8px 0}}.links{{display:flex;justify-content:space-between;align-items:center;margin:12px 0 0;font-size:14px}}.links a{{color:var(--acc);text-decoration:none;font-weight:600}}.pid{{color:var(--mute);font-size:12px}}
footer{{max-width:760px;margin:0 auto;padding:0 20px 50px;color:var(--mute);font-size:13px}}
</style></head><body>
<header><h1>RimWorld Mods</h1><p>직접 만든 RimWorld 모드 모음 — 글처럼 쭉 읽는 갤러리</p></header>
<nav>{"".join(f'<a href="#{m["dir"].lower()}">{html.escape(m["dir"])}</a>' for m in MODS)}<a href="https://github.com/laseraugawm/rimworld-mods">GitHub</a></nav>
<main>
{chr(10).join(posts)}
</main>
<footer>이 페이지는 <code>docs/build_gallery.py</code> 로 모드 폴더에서 자동 생성됩니다. 모드를 추가하려면 스크립트의 <code>MODS</code> 목록에 항목을 넣고 다시 실행하세요.</footer>
</body></html>'''
open(os.path.join(ROOT, "docs", "index.html"), "w", encoding="utf-8").write(page)
print("docs/index.html written:", len(posts), "posts")
