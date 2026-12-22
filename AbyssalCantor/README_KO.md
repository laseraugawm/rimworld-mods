# Nerida Vael — Abyssal Cantor (RimWorld 1.7)

EclipseWarden 다음 단계로 만든 완전 오리지널 캐릭터 모드. 심해 테마.

## 설치
릴리즈의 `AbyssalCantor-*.zip` 을 풀어 `RimWorld/Mods/` 에 넣고 Harmony 와 함께 켭니다.

## 내용
- **조류(Tide) 게이지**: 할버드 타격(+6)·스킬 적중으로 차오르고(0~100) 스킬이 소모합니다. 비워 두면 서서히 줄어듭니다.
- **스킬**: 역류 돌진(15) · 조수의 창(20) · 수압의 장막(25) · 균열 연쇄(40) · 소용돌이(35) · 심연 강하(100, 궁극기)
- **소금기 표식**: 최대 3중첩, 중첩마다 받는 피해 +10%.
- **연출**: 프레임 플립북 이펙트 7종(71프레임), 36프레임 컷인, 물 테마 사운드 16종.

## 에셋 재생성
`python tools/gen_assets.py` (텍스처·컷인), `python tools/gen_sounds.py` (WAV), `python tools/gen_fx_sounds.py` (Effects/Sounds Def).
빌드: `cd Source && dotnet build -c Release`. 검증: `python tools/validate_defs.py`.

## 검증 상태
실제 게임(1.7)에서 로드 오류 0건, 6개 스킬 시전·조류 소모/잠금 메시지 확인. 사운드 재생, 세이브/로드, 아군 UI에서의 직접 시전은 이번 버전에서 확인하지 않았습니다.
모든 그림은 numpy/PIL 로 절차적으로 생성한 것이라 손그림 수준의 디테일은 없습니다. 커스텀 셰이더(AssetBundle)는 만들지 못해 바닐라 셰이더(가산 합성)만 씁니다.
