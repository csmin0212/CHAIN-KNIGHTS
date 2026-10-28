# D 추가 제작: 모험가 길드의 서류

기준 문서: [아트 컨셉](../아트_컨셉.md), [에셋 목록 D](../에셋_목록.md).

## 완료한 제작
- 도장·종이 UI 7개 신규 제작.
- 여백 없는 HP바 2개를 같은 파일명으로 교체. 기존 .meta/GUID는 유지했다.
- 직업×속성 공용 카드 그림 20장과 직업별 기본 그림 4장.
- 도장·카드 뒤집기·메모 효과음 3개.

이번 제작은 그래픽 33개(신규 31, 교체 2)와 효과음 3개다.
A~C 납품과 합친 최종 사용 파일은 PNG 106개, 사운드 17개다.

## UI
모두 Assets/Resources/Art/UI 아래에 있다.

| 파일 | 크기 | 설정 |
|---|---|---|
| ui_wax_seal.png | 256×256 | 중앙은 글자를 얹는 빈 붉은 봉랍 면 |
| ui_stamp_ring.png | 256×256 | 중앙 투명, 붉은 잉크 이중 원 |
| ui_pin.png | 64×64 | 황동 압정 |
| ui_tag_paper.png | 240×64 | 9-slice 8px |
| ui_memo_note.png | 200×60 | 9-slice 12px, 오른쪽 위 접힘 |
| ui_quest_paper.png | 320×200 | 9-slice 16px, 얕게 찢긴 종이 가장자리 |
| ui_cost_coin.png | 64×64 | 황동 나침반 주화 |
| ui_hp_frame.png | 320×24 | 9-slice 좌/하/우/상 = 8/4/8/4px, 가운데 투명 |
| ui_hp_fill.png | 320×24 | 같은 9-slice, 코드 tint용 흰색 |

HP바는 두 파일 모두 유효 그림이 세로 0~23행을 사용한다. 바깥 여백을 잘라낸 최종 규격이다.
채움은 꽉 찬 직사각형이므로 RGBA지만 바깥의 완전 투명 픽셀이 없을 수 있다.
교체 전 HP 그림은 Archive/before_document_pass에 보관했다.
게임의 Ui.Bar는 현재 도형을 쓰므로 새 HP 그림 연결은 개발 작업으로 남아 있다.

[UI 전체 미리보기](DocumentPreviews/ui.png)

## 카드 그림
모두 Assets/Resources/Art/Cards 아래, 400×316 PNG다.
기존 직업별 초상화를 이미지 생성의 인물 참조로 사용했다.
얼굴, 머리, 복장 색을 유지하고 직업별 기술 동작과 속성 효과를 바꿨다.
카드 창을 채우는 불투명 장면 그림이며 글자·테두리·카드 프레임은 포함하지 않는다.

| 직업 | 속성별 파일 5개 | 기본 파일 |
|---|---|---|
| 전사 | card_art_warrior_fire / ice / wind / light / dark.png | card_art_warrior.png |
| 수호자 | card_art_guardian_fire / ice / wind / light / dark.png | card_art_guardian.png |
| 마법사 | card_art_mage_fire / ice / wind / light / dark.png | card_art_mage.png |
| 사제 | card_art_priest_fire / ice / wind / light / dark.png | card_art_priest.png |

표의 축약된 각 속성 파일은 같은 접두어를 사용한다. 예: card_art_guardian_ice.png.
기존 코드가 card_{번호} → card_art_{직업}_{속성} → card_art_{직업} 순으로 읽는다.
★4~5 카드별 개별 그림은 선택 제작이며 이번에는 만들지 않았다.

[카드 24장 미리보기](DocumentPreviews/cards.png)

## 효과음
Assets/Resources/Audio 아래. 외부 샘플 없이 직접 합성한 첫 제작본이다.
44.1kHz, mono, 16-bit PCM WAV.

| 파일 | 길이 | 내용 |
|---|---:|---|
| sfx_stamp.wav | 0.28초 | 낮은 몸통음과 짧은 접촉음의 묵직한 도장 |
| sfx_card_flip.wav | 0.30초 | 종이가 휘고 내려앉는 짧은 소리 |
| sfx_memo.wav | 0.16초 | 신호 쪽지용 가벼운 소리 |

최종 게임 내 청취·음량 밸런스 검수는 별도다.

## 검증
- 통합 파일 검사: PNG 106개, 오디오 17개, 오류 0개.
- HP 상하 여백, 흰색 채움, 도장 중앙 투명, 봉랍 중앙 불투명을 확인했다.
- Unity 6000.3.17f1 배치 검사: 텍스처 106개, 스프라이트 118개, 오디오 17개, 걷기 클립 8개, 오류 0개.
- [파일 검사](guild_delivery_audit.json), [Unity 검사](guild_unity_import_report.json).

## 제작 도구와 기록
- 기본 제공 image_gen을 사용했다. 카드 그림은 실제 초상화 파일을 인물 참조로 넣었다.
- 프롬프트 원문: document_assets_manifest.json. 원본 경로: document_asset_sources.json.
- 공통 프롬프트: 절제된 모험가 길드의 서류, 차콜·황동·양피지·붉은 봉랍, 글자 없는 개별 UI, 기존 인물의 정체성을 유지한 기술 장면.
- 이미지 내보내기: Tools/ArtPipeline/export_document_art.ps1.
- 효과음 합성: Tools/ArtPipeline/create_document_audio.py.
- 기존 통합 manifest/source에도 이번 항목을 반영했다. HP바 항목은 새 규격으로 갱신했다.

## 남은 항목
- 카드 번호별 개별 그림: 선택 제작. 공용 24장으로 우선 대응.
- 고운바탕·Noto Sans KR·Cinzel 파일 추가와 연결: 개발 담당.
- 새 HP바 그림을 Ui.Bar에 연결: 개발 담당.
- 실제 게임 화면에서 배치·가독성·오디오 밸런스 최종 확인.

