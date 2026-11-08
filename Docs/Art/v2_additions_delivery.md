# 2026-10-30 에셋 목록 대조·누락 보완

첨부된 에셋 목록과 실제 Resources 파일을 대조했다. 기존 v2 그림 145종과 글꼴 4파일은 존재하고 검사에 통과했으며, 유지 대상 v1 목록 104항목도 누락이 없었다. 번호 카드 84장이 모두 있어 공용 카드 대체 그림 24장은 새 제작에서 제외했다.

이번에 남은 필수 34종과 선택 효과음 3종, 총 37파일을 완성했다.

| 납품 | 수 | 경로·기록 |
|---|---:|---|
| 광장 걷기 시트 | 5 | `Assets/Resources/Art/Lobby/lobby_sprite_*.png` |
| 광장 달리기 시트 | 4 | 같은 폴더의 `*_run.png` |
| 의뢰 분류·광장 장소 아이콘 | 8 | `Assets/Resources/Art/Icons/icon_cat_*.png`, `icon_poi_*.png` |
| BGM | 3 | `Assets/Resources/Audio/bgm_*.ogg` |
| 필수·선택 효과음 | 17 | `Assets/Resources/Audio/sfx_*.wav` |

## 제작 방법과 기록

도트는 **built-in image_gen**으로 캐릭터별 걷기 1장·달리기 1장을 생성했다(접수원은 걷기만). 전신 일러스트를 인물 참조로 삼고 가렌 시트를 공통 도트 스타일 참조로 사용했다. `v2_lobby_delivery.json`에 원본 경로·파일 해시·걷기 프롬프트 요약·달리기 프롬프트와 참조를 보관한다. 원본 PNG는 Codex generated_images에 보존하고, 게임이 읽는 최종 PNG는 모두 프로젝트에 저장했다.

`Tools/ArtPipeline/export_lobby_sheets.ps1`은 생성 원본의 4×4 셀을 읽어 32×48 프레임에 정렬한다. 최근접 샘플링·알파 임계값·팔레트 정규화로 투명 배경과 24색 이하를 보장하며, 모든 셀의 발끝을 y45에 맞춘다. Unity는 Point 필터·압축 없음·밉맵 없음으로 가져온다. 기존 자리표시자는 `Archive/before_v2_lobby/`에 보존했다.

금선 아이콘은 단순 도형에 적합한 직접 제작 방식으로 `create_lobby_icons.ps1`에서 그렸다. 선색은 길드 금, 배경은 투명이며 분류 64×64·장소 48×48이다. 원본 소스는 해당 스크립트, 납품 해시는 `v2_lobby_icons_delivery.json`이다.

BGM은 원곡 MIDI 편곡을 피아노·현악·금관·합창 등의 샘플 악기로 렌더링했다. 사용한 **GeneralUser GS 2.0.3 / S. Christian Collins**의 [공식 배포·이용 안내](https://www.schristiancollins.com/generaluser)와 라이선스는 `Licenses/GeneralUser-GS-LICENSE.txt`에 기록했다. SoundFont 파일은 게임에 포함하지 않으며 완성 OGG만 사용한다. MIDI 악보는 `AudioScores/`, 렌더링 도구는 `create_v2_audio.py`, 원본과 해시는 `v2_audio_delivery.json`을 참고한다. 기존 음악을 반복 복사한 결과가 아니다.

로비는 90 BPM·32마디(85.33초), 일반 전투는 112 BPM·40마디(85.71초), 보스는 128 BPM·64마디(120초)다. 약 1분 30초의 두 곡은 프레이즈 단위에 맞춰 길이를 정했다. OGG는 44.1kHz 스테레오이며 연주 잔향이 다음 주기로 이어지도록 렌더링했다. 효과음은 새로 겹쳐 만든 Foley와 악기 큐로, WAV 44.1kHz 16bit 모노다. 이전 사운드는 `Archive/before_v2_audio/`에 보존했다.

## 연결과 검증

기존 코드가 읽는 이름으로 저장해 걷기·Shift 달리기·분류 탭·장소 핀에 연결했다. 추가한 `sfx_wave`는 무리 교체, `sfx_cutin`은 보스 기술 컷인, `sfx_reward`는 결과의 보상 표시에서 재생하며 기존 소리로의 대체도 유지한다.

`verify_v2_additions.py`는 새 그림 17종·사운드 20종·글꼴 4파일을 검사한다. 크기·투명도·24색 팔레트·16셀 기준선·해시·메타·오디오 형식·클리핑·루프 경계 검사 오류 0건이다. 기존 v2 그림 145종 검사도 통과했다. Unity 가져오기 보고서는 텍스처 254개·스프라이트 266개·오디오 20개, 오류 0건이다. 최종 Windows 빌드가 성공했고 실행 캡처에서 새 광장 도트·장소 핀·의뢰 분류 화면을 확인했다.

미리보기: `V2Previews/lobby_all.png`, `V2Previews/lobby_icons.png`.

실행 파일: `Builds/V2Art/ChainKnights.exe`.
