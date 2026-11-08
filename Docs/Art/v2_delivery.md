# v2 그림 납품

그림 145종을 built-in image_gen으로 제작했다. 이번 추가분은 카드 84장, 적 9종, 배경 2장, UI 16종으로 111종이다. 기존 캐릭터 34종과 합쳐 v2 프롬프트 목록 전체를 채웠다.

- 게임 파일: `Assets/Resources/Art/`
- 전체 납품·원본 경로·SHA256: `Docs/Art/v2_delivery.json`
- 실제 생성 프롬프트·참조·원본·내보내기 기록: `Docs/Art/V2GenerationRecords/`
- 캐릭터 기록: `Docs/Art/v2_character_delivery.json`
- 검증 결과: `Docs/Art/v2_asset_audit.json`, `Docs/Art/v2_character_audit.json`
- 전체 미리보기: `Docs/Art/V2Previews/`
- 교체 전 파일: `Docs/Art/Archive/before_v2_pass/`

캐릭터·적·UI는 알파를 보존하고, 카드와 배경은 불투명으로 저장했다. 카드 틀의 일러스트 창은 투명하다. 동일 인물의 카드 변주는 먼저 만든 그림을 참조했으며, 적 기사 3종은 해당 카드 인물을 참조했다. 이졸데 두 변주의 얼굴·금발 일관성도 보정했다.

`verify_v2_assets.py`와 `verify_v2_characters.py`는 목록 누락, 크기, 알파, 메타, 해시를 검사한다. `export_v2_asset.ps1`은 생성 원본에서 지정 크기의 PNG와 Sprite 메타를 내보낸다. `finalize_v2_delivery.py`는 실제 파일 해시를 전체 납품 목록에 기록한다.

카드 그림·희귀도 틀·종류 메달, 코스트 수정, 전투 버튼, 상성 바퀴, 메뉴 메달, 말풍선, 접수대·결과 배경을 화면에 연결했다. Unity 검증 빌드는 `ChainKnights.GuildArtTools.V2ArtBuild.BuildAndExit`로 가져오기 검사 후 `Builds/V2Art/ChainKnights.exe`를 만든다.

사운드 교체는 이 그림 납품에 포함되지 않는다. 기존 사운드가 유지된다.

검증: PNG 145종 검사 오류 0건, Unity 가져오기 검사 오류 0건(텍스처 237개), Windows 빌드 종료 코드 0. 실행 캡처에서 메인·덱·보급·일반 전투·상급 레이드의 새 그림과 HUD를 확인했다. 화면 확인 파일은 Codex 시각화 폴더의 `v2-all-art/`, `v2-all-art-raid/`에 있다.
상급 레이드 자동 캡처는 3턴을 마친 뒤 종료 코드 0으로 완료됐다. 일반 전투 캡처는 2턴 선택 화면까지 저장된 뒤 종료 코드 1로 끝났으며 로그에 원인이 남지 않았다. 위의 화면 확인은 저장된 실제 캡처를 기준으로 한다.
