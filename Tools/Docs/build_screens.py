"""
화면 구성 문서를 만든다 (PRISM 화면구성 v0.3과 같은 꼴): 데이터는 이 파일 하나, 출력은 둘.
  Docs/화면_구성.md    — 저장소에서 읽는 용
  Docs/화면_구성.html  — 브라우저로 보는 용 (스크린샷 썸네일 포함)
사용: python Tools/Docs/build_screens.py   (스크린샷은 Docs/Art/screens/*.jpg)
"""
import io, os, html

ROOT = os.path.join(os.path.dirname(__file__), "..", "..")
VERSION = "v0.3 · 2026-11-02"

# 상태: 구현됨 · 점검 필요 · 설계
SECTIONS = [
    {
        "id": "common", "title": "공통", "lead": "게임을 켜고, 이름을 정하고, 설정을 만지는 화면.",
        "screens": [
            {"name": "타이틀", "status": "구현됨", "shot": "title", "code": "TitleScreen.cs",
             "desc": "리링크풍. 길드 홀 그림 위 로고(금빛 후광), 한 줄 소개, 양쪽 실선 사이 PRESS ANY KEY(숨 쉬듯 깜빡임)와 한국어 안내. 저장이 있으면 이름·직업·깬 의뢰·명성 한 줄.",
             "items": ["아무 키 · 패드 A · 화면 클릭으로 시작", "왼쪽 아래 「게임 종료」 · 「크레딧」 띠, 오른쪽 아래 「체험 시작」 띠 (눌러도 시작되지 않는다)", "첫 실행이면 다음이 꿈(레이드) → 누구의 아침으로, 아니면 광장", "체험 모드(-festival 또는 「체험 시작」): 저장 요약 자리에 체험판 한 줄, 아무 키가 새 손님 → 꿈"],
             "next": ["꿈 (레이드)", "길드 앞 광장"],
             "issues": []},
            {"name": "꿈 (레이드 · 첫 전투 안내)", "status": "구현됨", "shot": "dream_battle", "code": "BattleScreen.Dream.cs · BattleScreen.DreamBoss.cs · Encounters.WhiteKing",
             "desc": "새 게임의 맨 앞. 언젠가의 겨울, 얼음 동굴에서 넷이 꿈 전용 보스 하얀 왕(눈보라 속 얼음 왕관의 거인 + 떠 있는 창의 결정 · 숨의 결정)과 싸운다. 출격 카드 뒤 등장 컷씬(검은 띠 · 그림자가 떠오름 · 눈이 켜지며 흔들림 · 「RAID BOSS / 하얀 왕」 · 넷의 한마디). 동료가 한마디씩 손패 · 코스트 · 속성 · 부위 · 신호 · 체인 · 예고를 알려 준다(말풍선 얼굴이 그 동료). 3턴엔 넷 모두 풍 카드를 쥐고(이사의 풍 체인 신호) 3턴 머리에 「흰 숨」 예고(가장자리 서리 · 눈보라), 넷 체인 컷인 → 흰 숨 → 하얀 화면에 왕의 말 「…잊어라. / 다시 만날 날까지.」 → 깨어나는 글. 꿈에선 HP가 1 아래로 안 깎여 아무도 쓰러지지 않는다. 설계와 초안 대사 Docs/설계_꿈.md.",
             "items": ["직접 조작은 가렌, 덱은 높은 성 카드 최대 레벨", "턴 머리마다 넷이 주고받는 대화 (VN 화면 · 말하는 쪽만 밝음 · 3턴 끝에 약속 CG 자리)", "결정이 깨지면 다음 턴 머리에 파괴 연출(조각 · 왕이 휘청 · 「창의 결정 파괴」 · 동료 한마디)", "보스 연출은 Enter · E · Space · 클릭 다음, Esc 넘기기. 연출 동안 시계 멈춤", "넷 체인 컷인: 화면이 비스듬한 세로 판 넷으로 갈리고 넷의 얼굴이 위아래 번갈아 꽂힌다. 판 사이에 속성 빛 번개가 꿈틀거리고, 아래 가운데에 금빛 로고 「FOUR CHAIN」 · 「넷이 한 속성으로 · 피해 ×1.6」, 로고 위로 빛이 한 번 훑는다 (보통 전투의 넷 체인도 같다)", "꿈 · 안내 중엔 동료가 내 신호를 반드시 따른다", "E · Enter 안내 다음, Esc 안내 건너뛰기", "일시정지 → 그만두기도 깨어나는 글로", "꿈을 본 뒤 첫 정찰의 마르그리트 안내는 짧은 쪽"],
             "next": ["누구의 아침으로"],
             "issues": ["대사는 초안 (사용자가 다시 써 넣는다)", "하얀 왕 · 결정 둘 그림은 11/18에 들어옴 (Docs/에셋_목록.md A-8)"]},
            {"name": "누구의 아침으로 (프롤로그)", "status": "구현됨", "shot": "pro_pick", "code": "BattleScreen.Prologue.cs",
             "desc": "타이틀 그림 위 어둠, 네 사람 전신이 나란히. 고른 사람만 밝고 크게, 아래 판에 그 사람의 한 줄. 설계는 Docs/설계_프롤로그.md.",
             "items": ["←→ · A D · 마우스 올리기로 고르기, Enter · E · 클릭으로 시작", "Esc는 타이틀 (체험 모드는 처음부터)"],
             "next": ["그 사람의 아침"],
             "issues": []},
            {"name": "그 사람의 아침 (소설 글 · 아침의 대화)", "status": "구현됨", "shot": "pro_morning", "code": "BattleScreen.Prologue.cs ShowProse · TownScript.Prologue.cs",
             "desc": "그 사람이 있던 자리(가렌 집 앞 · 이사 성문 밖 · 뤼미에르 여관 · 셀린 우물가)의 맵 위에 어둠을 깔고, 가운데 단에 소설 글 다섯 줄을 한 줄씩. 지난 줄은 흐려진다. 글이 걷히면 그 자리 사람(올가 · 보른 · 베르타 · 할머니)과 대화.",
             "items": ["E · Space · 클릭으로 다음 줄, Esc는 끝까지", "대화가 끝나면 왼쪽 위 「할 일 · 길드 홀 게시판」 칩과 길 안내(목적지가 화면 안이면 바닥 고리 + 금빛 화살촉, 밖이면 내 캐릭터 둘레를 도는 화살 + 남은 거리), 아래 가운데 걷기 안내", "고르지 않은 사람의 아침은 여관에서 그 사람을 처음 대표로 고를 때 한 번"],
             "next": ["길드 앞 광장"],
             "issues": []},
            {"name": "길드 홀 등록 (게시판 · 접수대 · 파티 이름)", "status": "구현됨", "shot": "pro_board", "code": "TownScript.Prologue.cs · BattleScreen.Dialogue.cs · NameEntry.cs",
             "desc": "게시판에서 E → 넷이 같은 쪽지를 잡는 장면(내레이션은 이름 없이 옅은 금빛 글). 오른쪽 입상은 말하는 사람(마르그리트 · 다른 세 영웅)으로 바뀌어 선다. 접수대에서 선택지 둘, 등록증 칸에 파티 이름(2~8자), 붉은 봉랍 도장.",
             "items": ["파티 이름 장난: 마르그리트 · 길드장이면 다시, 모험가 · 용사면 한마디", "선택지마다 마음 +1 (둘 다면 귀환 때 들국화 책갈피)", "「해 봤어요. 짧게요」면 전투 안내를 줄인다", "프롤로그 장면은 Esc로 끊기지 않는다 (▶▶로 넘긴다)"],
             "next": ["전투"],
             "issues": ["할머니는 아직 공용 마을 사람 그림"]},
            {"name": "설정", "status": "구현됨", "shot": "settings", "code": "Settings.cs",
             "desc": "어두운 유리 판, 하늘색 소제목으로 소리 · 화면 · 전투 · 저장. 고르는 칸은 육각 알약, 음량은 하늘색 막대와 마름모 손잡이. 언어 · 광장 서버 주소 · 저장 초기화(붉은 「정말 지우기」로 한 번 더 확인) · 종료 (체험 모드에는 종료가 없다, 타이틀도 같다).",
             "items": ["어느 화면에서나 모달로 열린다 (전투 중엔 시간이 멈춘다)", "해상도는 720p · 900p · 1080p · 1440p · 4K", "언어는 한국어/English, 다른 화면은 다시 열면 적용", "Esc 또는 「Esc 닫기」"],
             "next": ["직전 화면"],
             "issues": ["키 설정이 없다", "16:10보다 좁은 창은 안전 영역이 잘린다"]},
            {"name": "메뉴 · 일시정지", "status": "구현됨", "shot": "lobby_menu", "code": "BattleScreen.cs OpenMenu / OpenPause · Lobby.cs OpenLobbyMenu",
             "desc": "공통 메뉴 틀(OpenMenu). 광장: 계속 · 접수대 메뉴 · 설정 · 타이틀로. 전투: 계속 · 설정 · 의뢰 포기(파티 나가기) · 타이틀로.",
             "items": ["유리 판에 접수대와 같은 메뉴 띠 (첫 항목이 골라진 채 열린다, ↑↓ · Enter · Esc)", "위험한 것은 옅은 붉은 글씨", "전투 중엔 시간이 멈춘다"],
             "next": ["직전 화면", "접수대 메뉴", "타이틀"],
             "issues": []},
        ],
    },
    {
        "id": "plaza", "title": "마을 (메인)", "lead": "타이틀 다음의 메인. 카메라가 따라오는 큰 맵을 걸어 다니며 장소·NPC·상자와 상호작용하고, 서버가 있으면 같은 맵의 다른 사람이 보인다. 설계 Docs/설계_마을.md.",
        "screens": [
            {"name": "길드 앞 광장 (마을 맵)", "status": "구현됨", "shot": "town_plaza", "code": "BattleScreen.Lobby.cs / TownScene.cs / PlazaNet.cs · Core/Town/Town.cs · TownScene.cs · Server/",
             "desc": "도트 조각으로 짠 브렌 마을 광장(1280×720도트, 1도트=3px): 성벽으로 둘러싼 돌바닥 광장에 길드 홀·보급소·여관·집 3·대장간을 세우고, 울타리 친 정원 두 곳(우물·분수)과 노점·게시판·가로등, 시간대 빛(낮·저녁·밤: 서버에 붙으면 서버 시계로 5분마다 한 칸 — 모든 PC가 같은 시간, 혼자면 이긴 전투 + 여관에서 쉰 수로 돈다. 낮은 등불 꺼짐, 저녁은 남색 막 + 창문·가로등 빛무리, 밤은 짙은 막에 큰 등불). 바닥 가장자리는 노이즈로 깎고 배치는 preview_town.py로 먼저 본다. 사람은 96×144px로 소품과 앞뒤 정렬. 장소 4곳, NPC 4명(마르그리트·할리·올가·핍), 상자 2, 이스터에그 2(고양이·나침반), 아래 성문 아치가 들판 출구.",
             "items": ["WASD 걷기 · Shift 달리기 · E 상호작용 · 휠 · - = 확대 · 축소(0.75~1.5배, 이 PC에 남는다) · Enter 채팅 · Tab 접속자 · Esc 메뉴", "NPC 머리 위 표식: ! 의뢰 · ? 대표 고유 행동 · … 잡담", "숨은 상자는 가까이 가거나 탐문 힌트를 들으면 반짝인다", "서버에 붙으면 입장·이동·채팅·상태·맵·대표 직업·이름이 동기화 (대표를 바꾸면 다른 PC에서도 바로 바뀐다, 다른 맵 사람은 안 보인다)", "출구에 다가가면 「E → 가는 곳」, E를 눌러야 넘어간다 (밟기만 해서는 안 넘어간다)", "빈 채팅 칸에서 WASD · 화살표 · E를 누르면 채팅이 닫히고 그대로 걷는다 (Enter를 확인 키로 누른 손님이 갇히지 않게)"],
             "next": ["성문 밖 들판", "NPC 할 일 목록", "의뢰 접수", "게시판(파티)", "길드 보급", "덱 편성", "메뉴"],
             "issues": ["길드 홀 실내 없음 (가구 그림 in_*은 있음) · 지붕 뒤 반투명 가림 없음 · 바닥 경계가 사각형 그대로", "채팅 로그 스크롤·귓속말 없음", "장소 핀 아이콘 4종은 에셋 대기 (icon_poi_*)"]},
            {"name": "성문 밖 들판", "status": "구현됨", "shot": "town_field", "code": "BattleScreen.TownScene.cs · Core/Town/TownScene.cs TownScenes.Field",
             "desc": "두 번째 맵. 위쪽이 마을 성벽과 성문, 거기서 흙길이 굽이쳐 내려와 오른쪽으로 빠진다(길은 붓으로 그어 가장자리가 일렁인다). 구골 동상·바위·꽃밭·숲 가장자리(소나무). 보른(문지기)·이네스(사냥꾼), 상자 4(숨은 것 2), 구골 동상 이스터에그. 위 성문 아치가 광장으로 돌아가는 출구.",
             "items": ["보른 → 이네스 → 마르그리트 순으로 의뢰 줄기가 이어진다 (정찰 → 소탕 → 재료 던전 → 기사 보어스)", "가렌이 대표면 보른·이네스와 대련(1무리 전투)"],
             "next": ["광장", "NPC 할 일 목록", "출격 준비 (대련)"],
             "issues": ["배경은 전투 배경 bg_field_start를 1.5배로 늘린 자리표시자 (map_field_start 3840×2160 대기)", "바닥은 사각형 하나. 그림이 오면 길 모양으로"]},
            {"name": "길드 홀 안", "status": "구현됨", "shot": "town_hall", "code": "Core/Town/TownScene.cs TownScenes.Hall · BattleScreen.Lobby.cs (BuildLobbyPois)",
             "desc": "광장의 길드 홀 문으로 걸어 들어가면 실내(768×432도트). 뒷벽만 있는 무대식: 가운데 접수대 뒤에 마르그리트, 오른쪽 벽에 의뢰 게시판과 벽난로, 왼쪽에 책장과 2층 계단, 탁자 둘. 따뜻한 갈색 막과 벽난로·탁자 불빛. 아래 가운데 돌바닥 문으로 나간다.",
             "items": ["접수대 앞 E → 접수대 메뉴(혼자 출격·파티·덱·보급·도감·설정), 게시판 앞 E → 파티 모집. 실내에는 핀 없이 안내만", "마르그리트 할 일 목록(말 걸기·살펴보기)은 접수대 뒤에서", "광장의 길드 홀 문은 표식 없이 출구(닿으면 들어온다)", "벽에 붙은 가구는 늘 사람 뒤 (가려지지 않는다)"],
             "next": ["광장", "접수대 메뉴", "게시판(파티)"],
             "issues": ["2층 계단은 그림만 (올라가는 곳 없음)", "여관·보급소·집 실내 없음"]},
            {"name": "바깥 맵 5 (농가 길 · 숲길 · 요정 숲 · 숲 깊은 곳 · 옛 관문)", "status": "구현됨", "shot": "town_forest", "code": "Core/Town/TownScene.World.cs · Town.cs TownData.Maps",
             "desc": "들판 서쪽은 농가 길(테오·밭·우물), 동쪽은 숲길(옛 표지판·갈림길) → 요정 숲(재료 던전 입구 핀) → 숲 깊은 곳(옛 제단). 숲길 남쪽은 옛 관문(기사 토벌 입구 핀·토벌대원 말로). 출구마다 가는 곳 이름이 작게 보인다.",
             "items": ["요정 숲 입구 E → 의뢰 게시판 재료 던전 분류, Esc면 숲으로", "옛 관문 E → 기사 토벌 분류", "상자 8(숨은 것 6), 이스터에그 2(옛 표지판·옛 제단)", "테오 의뢰(구골 소탕) · 그레그 의뢰(골드 던전) · 베르타 의뢰(해안 정찰)는 같은 전투를 다른 사정으로", "소나무 우듬지 뒤에 서면 그 나무가 반투명 (사진)"],
             "next": ["성문 밖 들판", "의뢰 접수", "대화 (비주얼 노벨)"],
             "issues": ["마을 사람 다섯(테오·말로·베르타·니나·그레그)은 공용 townsfolk 그림이라 얼굴이 같다 (색만 다름)"]},
            {"name": "세계 지도 (M)", "status": "구현됨", "shot": "world_map", "code": "BattleScreen.WorldMap.cs · Town.cs TownData.Maps (Exits)",
             "desc": "마을 어디서든 M(패드 Select) 또는 Esc 메뉴 「세계 지도」. 열두 맵을 상자로, 출구를 선으로 잇는 안내판. 지금 있는 곳은 금테와 「나」, 의뢰가 있는 사람이 있는 맵은 「!」. 그림 지도가 아니라 어디로 가야 하는지만.",
             "items": ["열려 있는 동안 이동·대화 입력은 막힌다. M · Esc · 바깥 클릭으로 닫는다", "상자 자리는 WorldMapSpots에 손으로 (맵을 더하면 자리도 더한다)", "오른쪽 의뢰 일지: 보고할 것 → 진행 중 → 새 의뢰 (누가 · 무엇 · 어디), 아래에 마을 이야기·상자 모은 수"],
             "next": ["닫으면 그 자리"],
             "issues": ["상자를 눌러 가는 건 없다 (걸어가야 한다)"]},
            {"name": "실내 4 (여관 · 보급소 · 대장간 · 핍의 집)", "status": "구현됨", "shot": "town_inn", "code": "Core/Town/TownScene.World.cs · BattleScreen.Lobby.cs (BuildLobbyPois)",
             "desc": "광장 건물 문에 닿으면 들어간다. 여관: 베르타(말 걸기 · 방에서 쉬기 → 대표 고르기, 시간대 한 칸 · 살펴보기), 계단 옆 E → 덱 편성. 보급소: 니나, 카운터 E → 보급 상자. 대장간: 그레그, 작업대 E → 카드 강화(도감). 핍의 집: 편지 이스터에그(본 뒤 핍의 반응이 바뀐다), 숨은 상자.",
             "items": ["실내는 핀 없이 다가가면 안내만", "나가는 문은 아래 가운데 돌바닥"],
             "next": ["광장", "덱 편성", "길드 보급", "카드 도감"],
             "issues": []},
            {"name": "산 3 (산길 · 옛 성터 · 제단 고원)", "status": "구현됨", "shot": "town_pass", "code": "Core/Town/TownScene.World2.cs · Town.cs TownData.Maps",
             "desc": "옛 관문 아치를 지나면 산길(은둔자 로완의 오두막, 갈지자 옛 포장길, 벼랑 난간) → 옛 성터(무너진 성벽과 기둥, 나침반 바닥, 학자 엘리아스의 야영, 비석) → 제단 고원(구골 석상 넷이 지키는 제단, 레이드 입구 핀, 전망 난간과 벤치).",
             "items": ["로완 의뢰(고봉 정찰) → 엘리아스 의뢰(고봉 소탕): 같은 지역 의뢰를 산 사람들 사정으로", "엘리아스에게 뤼미에르가 탐문하면 옛 성터의 숨은 상자가 드러난다", "제단 고원 E → 의뢰 게시판 레이드 분류, Esc면 고원으로", "상자 3(숨은 것 3), 이스터에그 2(비석·전망)"],
             "next": ["옛 관문", "의뢰 접수 (레이드)", "대화 (비주얼 노벨)"],
             "issues": ["눈·돌길 타일이 없어 산도 흙·돌바닥 조합 (에셋 목록 A)"]},
            {"name": "마을 뒤 (뒷골목 · 올가의 집 · 할리 창고)", "status": "구현됨", "shot": "town_alley", "code": "Core/Town/TownScene.World2.cs",
             "desc": "광장 오른쪽 가장자리(분수 정원과 여관 사이)로 나가면 뒷골목(1280×480도트, 뒷담·낮은 담·상자 더미·벽보). 올가의 집(새 지팡이)과 할리 창고(외상 장부)로 들어간다.",
             "items": ["지팡이를 본 뒤 올가에게, 장부를 본 뒤 보른에게 말을 걸면 한 번씩 반응", "숨은 상자 2, 창고 상자 1"],
             "next": ["광장"],
             "issues": []},
            {"name": "언덕길 · 요정 샘", "status": "구현됨", "shot": "town_hill", "code": "Core/Town/TownScene.World2.cs",
             "desc": "농가 길 북쪽 샛길로 언덕길(언덕 위 나무와 벤치, 사냥꾼 브람의 야영). 숲 깊은 곳 동쪽으로 요정 샘(샘 하나와 나무 고리, 소원).",
             "items": ["브람 의뢰(경험 던전 중급)", "상자 2, 이스터에그 1(샘)"],
             "next": ["농가 길", "숲 깊은 곳"],
             "issues": ["사냥꾼·은둔자·학자도 공용 townsfolk 그림 (색만 다름)"]},
            {"name": "NPC 할 일 목록", "status": "구현됨", "shot": "town_list", "code": "BattleScreen.Lobby.cs (OpenInteractList) · Core/Town/Town.cs TownNpc.Actions",
             "desc": "옥토패스식. NPC 앞에서 E → 화면 아래 가운데에 이름·역할과 할 일(말 걸기 · 살펴보기 · 거래 · 방에서 쉬기 · 대표 고유 행동). ↑↓(십자키·스틱)로 커서, Enter·E·A 또는 1~4 또는 클릭, Esc·B 닫기.",
             "items": ["대표 고유 행동(가렌 대련 · 이사 흥정 · 뤼미에르 탐문 · 셀린 위로)은 내 대표가 아니면 「○○만」으로 잠겨 보인다", "살펴보기는 대표의 눈으로 본 한 줄을 내 말풍선에"],
             "next": ["대화 (비주얼 노벨)"],
             "issues": []},
            {"name": "대화 (비주얼 노벨)", "status": "구현됨", "shot": "town_dialogue", "code": "BattleScreen.Dialogue.cs · Core/Town/TownScript.cs",
             "desc": "비주얼 노벨·JRPG 식. 맵은 뒤에 어둡게 그대로 보이고, 전신 입상이 왼쪽(대표)·오른쪽(NPC)에 서며 말하는 쪽만 밝다. 아래 대사창: 왼쪽 얼굴 창(반신 그림), 이름·역할, 본문을 한 자씩, 오른쪽 위 기록·자동·건너뛰기 단추. 선택지는 화면 가운데 세로 목록, 번호 칩 (↑↓·십자키로 커서, Enter·E·A 고르기, 숫자 키·클릭도).",
             "items": ["E·Space·클릭 다음, Tab 지난 대사, Esc 그만. 자동(Ctrl+A)·건너뛰기는 선택지에서 멈춘다", "대사는 대표(가렌·이사·뤼미에르·셀린)마다 첫인사·반응·선택지가 바뀐다 (Docs/대사_지침.md)", "효과: 의뢰 수락/보고(보상), 거래(재료↔골드), 힌트(숨은 상자), 대련(출격 준비로), 흔들림", "대화가 끝나면 접수원은 할 일 메모 말풍선을 덧붙인다"],
             "next": ["마을", "출격 준비 (대련)"],
             "issues": ["대사 양: NPC 6명 × 노드 50여 개. 2일차 이후 마을 사람(공용)·추가 이스터에그 대사 필요"]},
            {"name": "접수대 메뉴", "status": "구현됨", "shot": "desk", "code": "DeskScreen.cs (ShowDesk) · UI/Kit.cs",
             "desc": "리링크풍 메인 메뉴 (Docs/UI_목업_리링크.html ①). 왼쪽 메뉴 띠 7개(혼자 출격 · 파티 모집 · 덱 편성 · 길드 보급 · 카드 도감 · 설정 · 광장으로), 가운데 접수원 전신, 오른쪽 위 재화 띠, 의뢰 일지(받은 의뢰만 · 없으면 비움)와 파티 네 사람(마름모 반신 · HP · 방어 · Lv · 속성), 아래 장 표시와 키 안내. 메뉴 띠 옆 꼬리표는 덱에 빈 칸이 있을 때만.",
             "items": ["광장 Esc 메뉴 → 「접수대 메뉴」로 들어온다", "마우스를 올리거나 ↑↓·W/S로 고르면 하늘색으로 차고, Enter·클릭으로 실행, Esc는 광장"],
             "next": ["의뢰 접수", "덱 편성", "길드 보급", "카드 도감", "설정", "광장"],
             "issues": ["광장 Esc 메뉴의 바로가기 모음으로 남긴다 (결정). 서버 방 목록이 생기면 「파티 모집」 띠가 그리로 간다", "목업의 「기록」 띠는 화면이 없어 뺐다"]},
            {"name": "게시판 · 파티 입구", "status": "점검 필요", "shot": "plaza_entry", "code": "BattleScreen.Coop.cs (ShowPlaza)",
             "desc": "방 열기(내 주소 표시) / 참가(주소 입력). 지금은 직접 연결(P2P).",
             "items": ["방을 열면 파티방으로", "주소를 적고 참가"],
             "next": ["파티방", "온 곳 (광장 게시판 / 접수대)"],
             "issues": ["전용 서버가 생겼으니 서버 방 목록(생성·참가)으로 바꿀 것 (설계: 「방 목록」)", "주소 입력은 서버 방식이 되면 사라진다"]},
        ],
    },
    {
        "id": "quest", "title": "의뢰와 출격", "lead": "몬스터 헌터식 접수대. 의뢰를 고르고, 직업을 정하고, 출격.",
        "screens": [
            {"name": "의뢰 접수", "status": "구현됨", "shot": "counter", "code": "BattleScreen.QuestCounter.cs",
             "desc": "리링크풍 의뢰 게시판 (목업 ③): 나무 틀 안 양피지(규칙 IX). 왼쪽에 분류 탭(FIELD · KNIGHT · DUNGEON · RAID)과 의뢰 줄(지역·무리·보스 알약, CLEAR / NEW / 「○○ 토벌 후」), 오른쪽에 현장 그림과 목적 · 적 · 보수 · 접수원 한마디.",
             "items": ["줄을 누르면 오른쪽만 바뀌고, 고른 줄을 또 누르거나 Enter면 수주 → 출격 준비", "Q E 분류 · ↑↓(W/S) 고르기 · Esc 돌아가기", "의뢰 일러스트(Art/Quests/quest_{id})가 있으면 현장 그림 대신 그 한 장"],
             "next": ["출격 준비", "접수대 메뉴 (Esc)"],
             "issues": ["파티 모집 · 덱 편성 바로가기는 접수대와 출격 준비로 옮겼다"]},
            {"name": "출격 준비", "status": "구현됨", "shot": "setup", "code": "BattleScreen.cs (ShowSetup)",
             "desc": "리링크풍 (목업 ②): 네 사람 카드(전신 · 평균 Lv · HP · 방어 · 덱 장수 · 코스트 · 주속성). 고른 사람이 PLAYER(하늘색, 웃는 얼굴), 나머지는 AI 동료. 제목 아래 수주한 의뢰 한 줄, 오른쪽 위 붉은 출격 띠.",
             "items": ["←→·클릭으로 고르기 (화면을 다시 그리지 않는다), 고른 카드를 또 누르거나 E면 덱 편성", "Q 의뢰 바꾸기 · Esc 돌아가기 · Enter 출격", "덱이 덜 찼으면 출격 띠가 어두워지고 이유가 아래에", "흐린 배경은 의뢰 일러스트 (없으면 접수대)"],
             "next": ["전투 (출격 카드)", "의뢰 접수", "덱 편성"],
             "issues": []},
        ],
    },
    {
        "id": "battle", "title": "전투", "lead": "괴밀아 배치. 카드를 고르고 확정하면 모두의 카드가 한 번에 공개된다.",
        "screens": [
            {"name": "전투 · 카드 고르기", "status": "구현됨", "shot": "battle_plan", "code": "BattleScreen.cs / BattleWidgets.cs / CardFace.cs",
             "desc": "위: 의뢰 패·파티·적·예고·상성 바퀴·시간. 아래: 내 흉상·HP·손패 부채꼴·코스트·신호 6개·패스·확정.",
             "items": ["카드 왼쪽 클릭 고르기, 오른쪽 클릭 상세, 숫자키 1~5, ←→ 커서, 패드", "카드를 적에게 끌어 놓으면 그 적을 노리고 고르기, 위로 끌면 고르기, 고른 카드를 아래로 끌면 빼기", "카드가 많으면 부채꼴이 좁아져 신호 판 밑으로 들어가지 않는다", "카드에 올리거나 커서를 대면 위에 두 줄 설명 (이름 · 코스트 · 분류 · 속성 · 지금 대상에게 약점 ×2 / ×½ · 효과)", "공격 카드 위 「약점 ×2」 금빛 알약 · 「×½」 회색 알약", "오른쪽 위 상성 고리: 큰 아이콘, 화 → 풍 → 빙 금빛 화살표, 광 ⇄ 암, 왼쪽에 대상의 속성 · 약점", "적을 눌러 대상, 아군을 눌러 회복 대상", "신호는 턴당 3번, 동료 말풍선", "내 부탁 신호(체인 · 부위 · 회복 · 방어)에 동료가 한마디로 답하고 카드를 바꾼다. 따를 확률은 이사 0.95 · 셀린 0.9 · 가렌 0.85 · 뤼미에르 0.7, 맞출 카드가 없으면 「없다」고 답한다 (회복 · 방어는 쥔 동료만 답한다). 협력에선 AI 자리가 사람의 마지막 부탁을 따른다", "H · 전투 규칙 창"],
             "next": ["공개 연출", "카드 상세", "전투 규칙", "일시정지"],
             "issues": ["협력에서 호스트 시계를 기다리는 동안 시간이 「…」로만 보인다", "영어에서 신호 버튼 글자가 빠듯하다"]},
            {"name": "전투 규칙", "status": "구현됨", "shot": "battle_rules", "code": "BattleScreen.Rules.cs",
             "desc": "어두운 유리 판에 두 단, 금빛 마름모 제목 열 개: 한 턴 · 코스트 · 속성 · 체인 · 처리 순서 · 신호 · 적 예고 · 부위 · 치명타 · 조작.",
             "items": ["H · 아래 키 줄의 「H 규칙」 · 패드 View로 열기", "H · Esc · E · Enter · 바깥 클릭으로 닫기", "혼자일 땐 여는 동안 시간이 멈춘다, 협력에선 시간은 흐르고 손패 키만 막힌다"],
             "next": ["전투"],
             "issues": []},
            {"name": "카드 상세", "status": "구현됨", "shot": "battle_detail", "code": "BattleScreen.CardDetail.cs",
             "desc": "큰 카드 + 통상/각성 효과 전문 + 지금 대상에 대한 상성.",
             "items": ["오른쪽 클릭 · 패드 Y", "Esc나 바깥 클릭으로 닫기, 시간은 계속 간다"],
             "next": ["전투"],
             "issues": []},
            {"name": "공개 연출", "status": "구현됨", "shot": "battle_resolve", "code": "BattleScreen.cs (PlayResolution)",
             "desc": "모두의 카드가 뒤집히고 체인·피해·회복·상태·적 행동이 순서대로 연출된다. 보스 컷인.",
             "items": ["설정의 연출 속도", "웨이브 클리어 띠, 승리/패배 띠"],
             "next": ["다음 턴", "보수 정산"],
             "issues": ["긴 턴(4인 × 여러 장)에서 15초를 넘길 때가 있다 → 빠름 기본값 검토"]},
            {"name": "첫 전투 안내", "status": "구현됨", "shot": "battle_tutorial", "code": "BattleScreen.Tutorial.cs",
             "desc": "접수원 말풍선 4개로 손패·코스트·대상·신호·확정을 안내하고, 2·3턴에 체인과 예고를 알려 준다.",
             "items": ["안내 중엔 시간이 멈춘다", "건너뛰기"],
             "next": ["전투"],
             "issues": ["협력 전투에서는 끈다 (호스트 시계가 돌아서)"]},
            {"name": "보수 정산", "status": "구현됨", "shot": "result", "code": "ResultScreen.cs · Core/Battle/ResultGrade.cs · BattleScreen.cs (ShowResult)",
             "desc": "리링크풍 (목업 ④): 금빛 QUEST COMPLETE / 붉은 QUEST FAILED, 은빛 평가 마름모(C~S+)와 평가 길, 걸린 턴 · 준 피해 · 최대 체인, 추가 목표 3개와 보수, 네 사람 카드(준 피해, 사제 회복 · 수호자 받아 낸 피해, MVP). 패배면 왜 졌는지 힌트.",
             "items": ["평가는 보여 주기만 (3체인 · 아무도 안 쓰러짐 · 6턴 안 → C~S, 셋 다 + 3턴 안이면 S+)", "네 사람 카드 위에 내 대표의 한마디 (이기고 질 때 직업마다 다른 말, result.sayWin/sayLose.{job})", "Enter 다음 의뢰(없으면 다시 하기) · R 다시 하기 · F 출격 준비 · Q 접수대", "협력이면 Enter 광장으로(파티 유지) · Q 나가기", "프롤로그의 첫 정찰이면 Enter 길드로(귀환 도장) · R 다시 하기 (체험이면 Q 처음부터)", "체험 노트북(협동)은 Enter 파티 모집", "흐린 배경은 의뢰 일러스트 (없으면 길드 홀 저녁)"],
             "next": ["출격 준비", "의뢰 접수", "접수대", "파티방"],
             "issues": ["전리품 카드 드랍 연출이 보상 한 줄뿐 (카드가 커지며 나오는 연출 검토)"]},
            {"name": "화면 전환 · 출격 카드", "status": "구현됨", "shot": "transition", "code": "UI/ScreenTransition.cs · BattleScreen.cs (ClearScreens, LaunchBattle, ShowResult)",
             "desc": "모든 화면 이동: 떠나는 화면이 살짝 밀리며 어두워지고 새 화면이 밝아진다. 출격: 남색 비스듬한 띠가 화면을 가르고 그 위에 QUEST START 카드(의뢰 일러스트 · 이름 · 설명)가 머문 뒤 띠와 함께 빠진다. 전투 → 결과도 같은 띠.",
             "items": ["카드가 떠 있는 동안 전투 시계 · 일시정지 · 첫 턴이 멈춰 있다", "화면을 그리는 첫 프레임이 무거워도 연출이 끝까지 보인다", "-transition 자동 촬영으로 프레임 단위 확인"],
             "next": ["전투", "보수 정산"],
             "issues": []},
        ],
    },
    {
        "id": "cards", "title": "카드", "lead": "덱을 짜고, 뽑고, 강화하는 화면.",
        "screens": [
            {"name": "덱 편성", "status": "구현됨", "shot": "deck", "code": "DeckScreen.cs / MiniCard.cs",
             "desc": "리링크풍: 왼쪽 직업 띠(마름모 반신, 내 직업에 PLAYER 표), 가운데 덱 10장 + 유리 판 두 장(하늘색 코스트 곡선 · 속성과 체인 조언), 오른쪽 유리 판 보유 카드(알약 필터), 왼쪽 아래 미리보기와 효과 전문.",
             "items": ["같은 이름 1장, 각성 카드 표시", "카드에 마우스를 올리면 크게", "Q E 직업 · A 자동 편성 · C 체인 편성 · X 비우기 · Esc 돌아가기 · Enter 저장", "출격 준비에서 왔으면 출격 준비로, 접수대에서 왔으면 접수대로 돌아간다"],
             "next": ["광장", "접수대 메뉴"],
             "issues": ["보유 카드가 많아지면 스크롤 위치가 저장되지 않는다"]},
            {"name": "길드 보급 (뽑기)", "status": "구현됨", "shot": "supply_result", "code": "GachaScreen.cs",
             "desc": "리링크풍: 왼쪽 수량 띠(1장 · 10장)와 접수원 한마디, 가운데 상자 → 카드가 날아와 뒤집힌다, 오른쪽 유리 판 확률 · 이번 보급 정산, 오른쪽 아래 붉은 SUPPLY 띠(결정)와 비용 · 보장 한 줄.",
             "items": ["10장은 ★4 이상 1장 보장", "이미 가진 카드는 명성으로", "증표가 모자라면 띠가 어두워지고 옆에 「길드 증표가 모자랍니다」", "Q E 수량 · Esc 돌아가기 · Enter 보급 받기"],
             "next": ["광장", "접수대 메뉴"],
             "issues": []},
            {"name": "카드 도감 (강화)", "status": "구현됨", "shot": "archive", "code": "CollectionScreen.cs",
             "desc": "리링크풍: 왼쪽 수집 수(하늘색 진행선) · 직업 띠 · 속성 알약, 가운데 유리 판 84장 격자(미발견은 ???, 고른 카드는 하늘빛 후광), 오른쪽 유리 판에 카드 · 정보 · 강화 전후 수치(초록) · 필요한 것(모자라면 붉게) · 남색 「5레벨 한 번에」와 붉은 「강화」 띠.",
             "items": ["왼쪽 아래 「마을 이야기 n / 12 · 펼치기」: 이스터에그 수첩 12칸(본 것은 제목·장소·대표의 한마디·그 자리의 한 줄, 못 본 것은 장소만 흐리게). 8개를 보면 올가의 이야기가 아래에 붙는다. Esc·바깥 클릭으로 닫기", "강화 재료·골드 소모", "강화 연출(빛 + Lv a→b)", "F 5레벨 · Esc 돌아가기 · Enter 강화"],
             "next": ["광장", "접수대 메뉴"],
             "issues": ["정렬(번호·★·속성)이 없다"]},
        ],
    },
    {
        "id": "coop", "title": "협력과 서버", "lead": "같이 하는 화면. 지금은 P2P 파티방, 서버로 옮기는 중.",
        "screens": [
            {"name": "파티방", "status": "점검 필요", "shot": "plaza_room", "code": "BattleScreen.Coop.cs / Core/Net/CoopRoom.cs",
             "desc": "호스트가 의뢰를 고르고, 자리 4칸(이름·직업·HP·준비 도장), 직업 칩, 준비 완료, 출발.",
             "items": ["빈자리는 AI", "방 주소(같은 공유기의 것이 가장 크게)와 TCP 포트, 참가는 주소 입력 · 최근 방 알약"],
             "next": ["협력 전투", "광장"],
             "issues": ["서버 방으로 옮기면 「방 주소」 대신 방 이름·인원·의뢰가 목록에 보여야 한다", "호스트가 바뀌는 경우(호스트 이탈)는 없다 → 서버 방이면 자연히 해결"]},
            {"name": "협력 전투", "status": "구현됨", "shot": "coop_battle", "code": "BattleScreen.Coop.cs",
             "desc": "같은 전투 화면. 내 선택은 호스트(앞으로 서버)에게 보내고, 공개는 호스트가 정한다. 턴마다 지문을 맞춘다.",
             "items": ["동료는 「선택 완료」만 보인다", "나간 사람 자리는 AI", "시간이 끝나면 고르던 카드를 보낸다"],
             "next": ["보수 정산"],
             "issues": ["판정이 호스트 PC에 있다 → 서버 이식(남은 작업 18)"]},
            {"name": "서버 연결 (설정 · 상태줄)", "status": "구현됨", "shot": "lobby_online", "code": "Settings.cs / PlazaNet.cs",
             "desc": "설정의 「광장 서버」 주소(바꾸면 바로 다시 연결), 광장 왼쪽 위 상태줄(연결 중/연결됨/오프라인 + 이유), 끊기면 10초 뒤 재시도.",
             "items": ["실행 인자 -server 로 덮어쓰기", "서버 오류는 토스트"],
             "next": ["광장"],
             "issues": []},
        ],
    },
    {
        "id": "planned", "title": "설계 단계 (아직 없는 화면)", "lead": "서버가 붙으면서 필요해지는 화면과, 완성도용 화면.",
        "screens": [
            {"name": "로그인", "status": "설계", "shot": None, "code": "—",
             "desc": "서버 저장이 생기면 이름 + 토큰(또는 비밀번호)으로 들어간다. 지금은 이름만.",
             "items": ["이름 중복·금칙어 검사는 서버", "오프라인(혼자) 모드는 계속 둔다"],
             "next": ["광장"], "issues": []},
            {"name": "방 목록 (게시판)", "status": "설계", "shot": None, "code": "—",
             "desc": "서버의 파티방 목록: 방 이름 · 의뢰 · 인원 n/4 · 상태. 만들기/참가/빠른 참가.",
             "items": ["광장 게시판 E로 열린다", "지금 P2P 입구를 대체"],
             "next": ["파티방"], "issues": []},
            {"name": "기록 · 업적", "status": "설계", "shot": None, "code": "—",
             "desc": "승패, 최대 체인, 의뢰별 최단 턴, 누적 피해를 한 화면에. 지금은 등록증 한 줄과 정산서의 「신기록」뿐.",
             "items": ["여관 또는 Esc 메뉴에서"],
             "next": ["광장"], "issues": []},
            {"name": "재연결 · 오류 안내", "status": "설계", "shot": None, "code": "—",
             "desc": "서버가 끊겼을 때 모달 안내(다시 시도 / 혼자 계속). 지금은 토스트와 상태줄.",
             "items": ["전투 중 끊김은 AI가 이어 두고 정산까지 간다"],
             "next": ["광장"], "issues": []},
            {"name": "크레딧", "status": "구현됨", "shot": None, "code": "CreditsPanel.cs · Editor/CreditsCopy.cs · Docs/CREDITS.txt",
             "desc": "타이틀 왼쪽 아래 「크레딧」 띠. 어두운 판에 제목 덩어리, 왼쪽 칸 음악 6곡(곡 이름 · 작곡가 · 금빛 라이선스), 오른쪽 칸 효과음 · 글꼴 · 도구. 「Enchanted Festival」은 CC-BY 3.0이라 표기가 조건. 빌드 폴더에도 CREDITS.txt와 Licenses/를 둔다.",
             "items": ["Esc · 아무 곳 클릭으로 닫기 (닫는 키가 시작으로 이어지지 않는다)", "autoshot -menus의 m4b_credits"],
             "next": ["타이틀"], "issues": []},
            {"name": "종료 확인", "status": "설계", "shot": None, "code": "—",
             "desc": "종료 전 확인 한 번.",
             "items": [],
             "next": ["타이틀"], "issues": []},
        ],
    },
]

JOURNEYS = [
    ("혼자", ["타이틀", "광장", "의뢰 접수", "출격 준비", "전투", "정산", "광장"]),
    ("처음 · 체험 (-festival)", ["타이틀", "누구의 아침으로", "그 사람의 아침", "광장 걷기", "길드 홀 등록", "첫 전투(안내)", "정산", "길드 홀 귀환", "성문 밖 보른"]),
    ("같이", ["광장", "게시판", "파티방", "협력 전투", "정산", "광장"]),
    ("카드", ["광장", "여관(덱 편성)", "보급소(길드 보급)", "도감(강화)", "광장"]),
]

STATUS_CLASS = {"구현됨": "done", "점검 필요": "check", "설계": "plan"}


def counts():
    total = sum(len(s["screens"]) for s in SECTIONS)
    by = {}
    for s in SECTIONS:
        for sc in s["screens"]:
            by[sc["status"]] = by.get(sc["status"], 0) + 1
    return total, by


def build_md():
    total, by = counts()
    out = [f"# CHAIN KNIGHTS · 화면 구성 {VERSION}", "",
           "> 게임의 모든 화면을 한 곳에 적는다: 역할, 구성, 다음 화면, **점검(고칠 것)**. 상태는 구현됨 · 점검 필요 · 설계.",
           f"> {len(SECTIONS)}구역 · {total}화면 · 구현됨 {by.get('구현됨', 0)} · 점검 필요 {by.get('점검 필요', 0)} · 설계 {by.get('설계', 0)}.",
           "> 생성: `python Tools/Docs/build_screens.py` (데이터는 그 파일). 브라우저용: `Docs/화면_구성.html`.", "",
           "## 여정", ""]
    for name, steps in JOURNEYS:
        out.append(f"- **{name}**: " + " → ".join(steps))
    out += ["", "## 화면 목록", "", "| 구역 | 화면 | 상태 | 점검 |", "|---|---|---|---|"]
    for s in SECTIONS:
        for sc in s["screens"]:
            out.append(f"| {s['title']} | {sc['name']} | {sc['status']} | {len(sc['issues'])} |")
    for s in SECTIONS:
        out += ["", f"## {s['title']}", "", s["lead"], ""]
        for sc in s["screens"]:
            out.append(f"### {sc['name']} · {sc['status']}")
            if sc["shot"]:
                out.append(f"![{sc['name']}](Art/screens/{sc['shot']}.jpg)")
            out.append("")
            out.append(sc["desc"] + f"  \n코드: `{sc['code']}`")
            out.append("")
            for item in sc["items"]:
                out.append(f"- {item}")
            out.append(f"- 다음 화면: {' · '.join(sc['next'])}")
            if sc["issues"]:
                out.append("")
                out.append("**점검**")
                for issue in sc["issues"]:
                    out.append(f"- [ ] {issue}")
            out.append("")
    return "\n".join(out) + "\n"


CSS = """
:root{--ink:#1d1d22;--line:#dcd8cf;--dim:#6f6a62;--gold:#b88f2d;--gold-bg:#fbf3dc;--check:#b5452b;--check-bg:#fdeae4;--plan:#6f6a62;--plan-bg:#eeece7;--paper:#fff}
*{box-sizing:border-box;margin:0;padding:0}
body{background:#efede8;font-family:'Noto Sans KR','Pretendard','Malgun Gothic',sans-serif;color:var(--ink);line-height:1.55}
.page{background:var(--paper);width:1180px;margin:24px auto;padding:48px 56px;box-shadow:0 6px 30px rgba(0,0,0,.12)}
.top{display:flex;justify-content:space-between;font-size:11px;color:var(--dim);letter-spacing:.5px;border-bottom:1px solid var(--line);padding-bottom:8px;margin-bottom:28px}
.eyebrow{font-size:11px;letter-spacing:3px;color:var(--gold);font-weight:700}
h1{font-size:30px;font-weight:900;margin:6px 0 10px}
h2{font-size:22px;font-weight:900;margin:0 0 6px}
.lead{color:var(--dim);font-size:14px;max-width:720px}
.stats{display:flex;gap:16px;margin:26px 0}
.stat{flex:1;border-top:2px solid var(--ink);padding-top:8px}
.stat b{font-size:28px;font-weight:900}
.stat small{display:block;color:var(--dim);font-size:12px}
.journey{border:1px solid var(--line);border-radius:6px;padding:14px 18px;margin:10px 0;display:flex;gap:16px;align-items:center}
.journey .who{width:70px;font-weight:700}
.journey .flow{display:flex;flex-wrap:wrap;gap:6px;align-items:center;font-size:13px}
.journey .step{border:1px solid var(--line);border-radius:4px;padding:3px 9px;background:#faf9f6}
.journey .arrow{color:var(--dim)}
table{border-collapse:collapse;width:100%;font-size:13px;margin:12px 0 30px}
th,td{text-align:left;padding:7px 8px;border-bottom:1px solid var(--line)}
th{color:var(--dim);font-weight:500;font-size:12px}
.badge{display:inline-block;font-size:11px;font-weight:700;padding:2px 8px;border-radius:3px;border:1px solid}
.badge.done{color:var(--gold);background:var(--gold-bg);border-color:var(--gold)}
.badge.check{color:var(--check);background:var(--check-bg);border-color:var(--check)}
.badge.plan{color:var(--plan);background:var(--plan-bg);border-color:#c9c5bc}
.section{margin-top:40px;padding-top:24px;border-top:1px solid var(--line)}
.section .num{font-size:12px;color:var(--dim);letter-spacing:2px}
.grid{display:grid;grid-template-columns:repeat(2,1fr);gap:18px;margin-top:16px}
.card{border:1px solid var(--line);border-radius:6px;overflow:hidden;background:#fff}
.card img{display:block;width:100%;aspect-ratio:16/9;object-fit:cover;border-bottom:1px solid var(--line)}
.card .wire{height:200px;background:repeating-linear-gradient(45deg,#f3f1ec 0 8px,#faf9f6 8px 16px);border-bottom:1px solid var(--line);display:flex;align-items:center;justify-content:center;color:var(--dim);font-size:13px}
.card .body{padding:14px 16px 16px}
.card .head{display:flex;justify-content:space-between;align-items:baseline;gap:8px}
.card h3{font-size:16px;font-weight:900}
.card .code{font-size:11px;color:var(--dim);margin:2px 0 8px;font-family:Consolas,monospace}
.card p{font-size:13px;margin-bottom:8px}
.card ul{font-size:12.5px;padding-left:18px;margin-bottom:8px}
.card ul li{margin:2px 0}
.card .next{font-size:12px;color:var(--dim)}
.card .issues{margin-top:8px;border-top:1px dashed var(--line);padding-top:8px}
.card .issues b{font-size:12px;color:var(--check)}
.card .issues ul{color:#7a3a2b}
.foot{margin-top:40px;border-top:1px solid var(--line);padding-top:8px;font-size:11px;color:var(--dim);display:flex;justify-content:space-between}
"""


def build_html():
    total, by = counts()
    e = html.escape
    parts = ["<!doctype html><html lang='ko'><head><meta charset='utf-8'><title>CHAIN KNIGHTS 화면 구성</title>",
             "<link rel='stylesheet' href='https://fonts.googleapis.com/css2?family=Noto+Sans+KR:wght@400;500;700;900&display=swap'>",
             f"<style>{CSS}</style></head><body><div class='page'>",
             f"<div class='top'><span>CHAIN KNIGHTS · 화면 구성</span><span>{e(VERSION)}</span></div>",
             "<div class='eyebrow'>GUILD · PLAZA · QUEST · BATTLE · CARDS · CO-OP</div>",
             "<h1>체인 나이츠, 화면 구성</h1>",
             "<p class='lead'>게임의 모든 화면을 역할 · 구성 · 다음 화면 · <b>점검</b>으로 정리한 문서. 금색은 구현된 화면, 빨간색은 구현됐지만 고칠 것이 있는 화면, 회색은 설계 단계.</p>",
             "<div class='stats'>",
             f"<div class='stat'><b>{len(SECTIONS)}</b><small>구역</small></div>",
             f"<div class='stat'><b>{total}</b><small>화면</small></div>",
             f"<div class='stat'><b>{by.get('구현됨', 0)}</b><small>구현됨</small></div>",
             f"<div class='stat'><b>{by.get('점검 필요', 0)}</b><small>점검 필요</small></div>",
             f"<div class='stat'><b>{by.get('설계', 0)}</b><small>설계</small></div>",
             f"<div class='stat'><b>{sum(len(sc['issues']) for s in SECTIONS for sc in s['screens'])}</b><small>점검 항목</small></div>",
             "</div><h2>여정</h2>"]
    for name, steps in JOURNEYS:
        flow = "<span class='arrow'>→</span>".join(f"<span class='step'>{e(st)}</span>" for st in steps)
        parts.append(f"<div class='journey'><div class='who'>{e(name)}</div><div class='flow'>{flow}</div></div>")
    parts.append("<h2 style='margin-top:26px'>화면 목록</h2><table><tr><th>구역</th><th>화면</th><th>상태</th><th>점검</th><th>코드</th></tr>")
    for s in SECTIONS:
        for sc in s["screens"]:
            parts.append(f"<tr><td>{e(s['title'])}</td><td><a href='#{s['id']}' style='color:inherit'>{e(sc['name'])}</a></td><td><span class='badge {STATUS_CLASS[sc['status']]}'>{e(sc['status'])}</span></td><td>{len(sc['issues'])}</td><td style='color:var(--dim);font-family:Consolas,monospace;font-size:11px'>{e(sc['code'])}</td></tr>")
    parts.append("</table>")
    for i, s in enumerate(SECTIONS):
        parts.append(f"<div class='section' id='{s['id']}'><div class='num'>{i}</div><h2>{e(s['title'])}</h2><p class='lead'>{e(s['lead'])}</p><div class='grid'>")
        for sc in s["screens"]:
            img = f"<img src='Art/screens/{sc['shot']}.jpg' alt=''>" if sc["shot"] else "<div class='wire'>와이어프레임 없음 · 설계 단계</div>"
            items = "".join(f"<li>{e(it)}</li>" for it in sc["items"])
            issues = ""
            if sc["issues"]:
                issues = "<div class='issues'><b>점검</b><ul>" + "".join(f"<li>{e(it)}</li>" for it in sc["issues"]) + "</ul></div>"
            parts.append(f"<div class='card'>{img}<div class='body'><div class='head'><h3>{e(sc['name'])}</h3><span class='badge {STATUS_CLASS[sc['status']]}'>{e(sc['status'])}</span></div>"
                         f"<div class='code'>{e(sc['code'])}</div><p>{e(sc['desc'])}</p><ul>{items}</ul><div class='next'>다음 화면: {e(' · '.join(sc['next']))}</div>{issues}</div></div>")
        parts.append("</div></div>")
    parts.append(f"<div class='foot'><span>CHAIN KNIGHTS 화면 구성 · Tools/Docs/build_screens.py 가 만든다</span><span>{e(VERSION)}</span></div></div></body></html>")
    return "".join(parts)


if __name__ == "__main__":
    md = build_md()
    html_text = build_html()
    io.open(os.path.join(ROOT, "Docs", "화면_구성.md"), "w", encoding="utf-8", newline="\n").write(md)
    io.open(os.path.join(ROOT, "Docs", "화면_구성.html"), "w", encoding="utf-8", newline="\n").write(html_text)
    total, by = counts()
    print("screens", total, by)
