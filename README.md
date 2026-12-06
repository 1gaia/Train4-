# 서울 지하철 4호선 운전 시뮬레이터

Unity `6000.6.8f1`에서 확인한 프로젝트입니다. Unity Hub에서 프로젝트 폴더를 열고, Project 창에서 `Assets/Scene/Oido_Run.unity`를 더블 클릭한 뒤 **Play**를 누릅니다. Game 탭에서 행선지를 고른 뒤 **운행 시작**을 누르거나 `Enter`를 누릅니다.

시작 화면에서 진접행·오이도행·사당행·안산행·불암산행과 출발역을 선택합니다. 출발역에서 `E`로 문을 열고 3초 뒤 `E`로 닫으면 `W`로 출발할 수 있습니다. `S`는 제동, `Space`는 비상 제동, `C`는 시점 변경, `R`은 구간 재시도입니다. 종착역에서 승하차가 끝나면 `R`로 행선지 선택 화면을 다시 엽니다.

오이도에서 시작하는 운행에는 오이도 안내가 나옵니다. 오이도 출발 후 정왕역부터, 다음 역 정차 지점까지 400m 이내로 접근하면 안내방송이 우선 재생됩니다. 안내 중에는 재생을 시작한 거리가 화면에 표시됩니다.

Game 창의 **역 둘러보기** 또는 `M`으로 51개 역을 검색해 바로 볼 수 있습니다. **승강장**과 **상공** 시점을 고를 수 있고, `Esc` 또는 **돌아가기**를 누르면 같은 위치와 상태에서 운행을 이어갑니다. **이 역으로 열차 이동**을 누르면 선택한 역에 정차한 상태로 새 운행을 시작합니다. 버튼 위에 새 행선지가 표시됩니다.

시작 화면의 **터널 생존**에서는 인덕원역에서 출발하는 공포 챕터 **신호 0번**을 실행할 수 있습니다. 조작법과 씬·이벤트 편집 방법은 [신호 0번 안내](docs/Signal-Zero.md)에 있습니다.

## 1. 코드

### 오이도–진접 51개 역 운행

| 파일 | 담당 기능 |
| --- | --- |
| [Line4Drive.cs](Assets/Script/OidoLine4/Line4Drive.cs) | 가속·제동, 정차 판정, 출입문, 점수, 카메라, 운행 화면과 사운드 |
| [RouteSchedule.cs](Assets/Script/OidoLine4/RouteSchedule.cs) | 역 번호·이름, 정차 위치, 터널 구간 |
| [TrackAlignment.cs](Assets/Script/OidoLine4/TrackAlignment.cs) | 오이도–정왕 스플라인과 노선 거리 계산 |
| [MappedTrack.cs](Assets/Script/OidoLine4/MappedTrack.cs) | 정왕–진접 선형, 역 사이의 실제 이동거리와 곡선 경고 구간 |
| [TrackStructures.cs](Assets/Script/OidoLine4/TrackStructures.cs) | 위치에 따른 지상·터널·교량 구분 |
| [TrackElevation.cs](Assets/Script/OidoLine4/TrackElevation.cs) | 고가 구간의 높이와 경사, 복선 각각의 3차원 주행거리 계산 |
| [RailwayCorridor.cs](Assets/Script/OidoLine4/RailwayCorridor.cs) | 선로 주변 터널·교량·전차선의 청크 메시 생성 |
| [RailwayTrack.cs](Assets/Script/OidoLine4/RailwayTrack.cs) | 표준궤 레일·침목·도상 메시 생성과 주변 청크 관리 |
| [PassengerFlow.cs](Assets/Script/OidoLine4/PassengerFlow.cs) | 승객 모델 생성, 대기·승차·하차 움직임 |
| [PassengerFabric.shader](Assets/Script/OidoLine4/PassengerFabric.shader) | 승객 의상 셰이더 |

### Unity 에디터용 코드

| 파일 | 담당 기능 |
| --- | --- |
| [Line4Setup.cs](Assets/Script/OidoLine4/Editor/Line4Setup.cs) | 초기 빈 씬에서 운행 씬 열기, 열차와 운행 씬 구성 |
| [Line4Environment.cs](Assets/Script/OidoLine4/Editor/Line4Environment.cs) | 선로, 터널, 승강장, 주변 배경 메시 생성 |
| [StationDetails.cs](Assets/Script/OidoLine4/Editor/StationDetails.cs) | 역별 지붕과 안내 표지 구성 |
| [JinjeopBuild.cs](Assets/Script/OidoLine4/Editor/JinjeopBuild.cs) | 금정 이후 진접까지의 노선 확장, 정차 점수와 승하차 동작 검증 |
| [RailwayModule.cs](Assets/Script/Line4Drive/Editor/RailwayModule.cs) | 두 운행 씬을 생성할 때 40m 복선 모듈을 배치 |

혜화–동대문역사문화공원 3개 역 운행에는 별도 [운행 코드](Assets/Script/Line4Drive/Line4Drive.cs), [씬 구성 코드](Assets/Script/Line4Drive/Editor/Line4Setup.cs), [환경 생성 코드](Assets/Script/Line4Drive/Editor/Line4Environment.cs)가 있습니다.

## 2. Unity 씬

| 씬 | 용도 |
| --- | --- |
| [Oido_Run.unity](Assets/Scene/Oido_Run.unity) | 기본 실행 씬. 오이도에서 진접까지 51개 역 운행 |
| [Line4_Run.unity](Assets/Scene/Line4_Run.unity) | 혜화 → 동대문 → 동대문역사문화공원 3개 역 운행 |
| [Previous_Untitled.unity](Assets/Scene/Backup/Previous_Untitled.unity) | 초기 카메라와 조명이 있는 이전 씬 백업 |
| [0.unity](Assets/Scene/Backup/_Recovery/0.unity) | Unity 복구본 |

빌드에는 위 표의 첫 두 씬이 등록돼 있습니다. [씬 목록 설정](ProjectSettings/EditorBuildSettings.asset)

`Oido_Run`의 Hierarchy에서 `Line 4 | Route operation`은 운행 컨트롤러, `4054 | Ten-car consist`는 열차, `Driving camera`는 게임 카메라입니다. 노선 오브젝트는 `Oido - Geumjeong`과 `Geumjeong - Jinjeop`으로 나뉩니다.

선로·역·터널의 메시와 재질은 `Assets/OidoLine4/` 아래 [RouteAssets](Assets/OidoLine4/RouteAssets), [GeumjeongStations](Assets/OidoLine4/GeumjeongStations), [JinjeopStations](Assets/OidoLine4/JinjeopStations)에 있습니다. [Signs](Assets/OidoLine4/Signs)에는 역명과 안내 표지 이미지가 있습니다. 3개 역 씬의 환경 에셋은 [별도 RouteAssets 폴더](Assets/Line4Drive/RouteAssets)에 있습니다.

### 오이도–진접 선형

Project 창에서 [OidoAlignment](Assets/Resources/OidoAlignment.asset)를 선택하세요. Inspector에서 **Edit route in Scene view**를 켜고 **Section**에서 원하는 역 사이를 고르세요. **선로 전방 보기**는 편집 씬의 해당 역에서 수평으로 앞을 봅니다. **Frame selected section**은 지도 경로 전체를 30° 사선으로 보여줍니다. 오이도–정왕은 흰 제어점을 직접 옮길 수 있습니다. 정왕 이후 좌표는 [Line4MappedTrack.csv](Assets/Resources/Line4MappedTrack.csv)에 있으며, 첫 열은 `RouteSchedule`의 출발역 인덱스이고 나머지 두 열은 정왕을 원점으로 한 X, Z(미터)입니다. `Oido_Run`에서 Play를 누르면 새 경로로 주행할 수 있습니다.

평면 선형은 OpenStreetMap의 정차점과 연결된 선로에서 추출했습니다. 오이도–정왕의 기존 지도 기반 경로와 두 노선 관계에서 가져온 구간을 이었습니다. 기존 승강장, 10량 열차 및 스크린도어에 맞춰 정차점 앞 약 225m와 출발부 약 60m를 직선으로 맞추고 바깥쪽에서 지도 선형에 연결합니다. 게임에서 표시하는 거리는 이 경로를 따라 계산하므로 영업거리표와 차이가 있을 수 있습니다. CSV 좌표 데이터는 OpenStreetMap 기여자의 ODbL 1.0 자료를 바탕으로 합니다. [오이도–불암산 관계](https://www.openstreetmap.org/relation/4744311) · [사당–진접 관계](https://www.openstreetmap.org/relation/13675921) · [OpenStreetMap 기여자 및 이용 조건](https://www.openstreetmap.org/copyright) · [한국철도공사 노선 자료](https://info.korail.com/info/contents.do?key=1446)

복선 중심 간격은 기존 승강장 규격인 5.3m입니다. [Line4Structures.json](Assets/Resources/Line4Structures.json)에 공개 선로의 터널·교량 시작과 끝을 역간거리 비율로 저장합니다. `kind`의 값 1은 터널, 2는 교량입니다. 상록수–반월과 대야미–수리산의 짧은 터널, 동작대교, 쌍문–창동의 지상 전환, 별내별가람–오남의 지상 교량을 반영했습니다. 선로, 터널, 교량, 전차선은 동일한 경로와 청크 범위에서 생성됩니다.

오이도역의 승강장 구간은 [2면 4선 구조](https://en.wikipedia.org/wiki/Oido_station)를 반영합니다. [OidoStationTracks.cs](Assets/Script/OidoLine4/OidoStationTracks.cs)가 기존 두 섬식 승강장 바깥 선로를 추가하며, 현재 모델에 맞춘 선로 중심은 X = -8.34m, 0m, 5.3m, 13.64m입니다. 네 선로 모두 표준궤와 0.6m 침목 간격을 사용하고 기존 청크와 함께 표시·해제됩니다. 연결부에서 두 선로가 가까워지면 긴 침목을 공유합니다. 바깥 선로의 스크린도어는 면별로 메시를 합쳐 닫힌 상태로 배치했습니다. **Tools → Line 4 → Restore Oido four tracks**로 스크린도어 배치를 다시 적용할 수 있습니다.

현재 운행 열차는 기존 선로를 계속 사용합니다. 역 앞의 바깥 선로 연결 곡선은 게임 모델에 맞춘 간략 배치이며, 실제 분기기의 위치·형식, 시흥차량기지 인입선 전체와 분기 전환·신호 연동은 아직 재현하지 않았습니다.

2026-11-18에 네이버 지도의 공개 역 안내에서 51개 역 이름을 확인했습니다. 네이버의 세부 지도 화면은 접근 제한으로 곡률을 직접 대조하지 못했습니다. 구조 경계 좌표는 OpenStreetMap에서 가져왔고, 동작대교와 쌍문–불암산 지상 구간 및 진접선 지상 교량은 지자체 공개 자료로 추가 확인했습니다. [네이버 동작역](https://pts.map.naver.com/end-subway/ends/web/431/home) · [네이버 이촌역](https://pts.map.naver.com/end-subway/ends/web/430/home) · [네이버 창동역](https://pts.map.naver.com/end-subway/ends/web/412/home) · [서울시 지상철도 자료](https://mas.smc.seoul.kr/attach/record/SEOUL/appendix/a11/A0060751.pdf) · [서울시 진접선 소개](https://mediahub.seoul.go.kr/news/article/newsArticlePrintPopup.do?articleNo=2004060)

초지·고잔·중앙역의 고가 높이는 [Line4Elevation.json](Assets/Resources/Line4Elevation.json)에서 설정합니다. 선로 기준 높이는 각각 4.845m, 4.645m, 5.345m이며, 제공된 모델의 기둥 바닥을 기존 지면 -0.42m에 맞춘 게임용 값입니다. 역 승강장과 모델이 차지하는 구간은 수평으로 유지하고, 역 사이와 기존 지상 선로 연결부는 부드러운 경사로 잇습니다. 열차·레일·침목·승객·승강장은 같은 높이 경로를 사용하며 주변 도로와 건물은 지면에 유지됩니다. 원본 모델의 고가 상판과 기둥이 보이고, 역 사이에는 청크 단위 상판과 수직 교각이 생성됩니다. 고잔역의 지상 2층 승강장 구조는 [코레일 역 안내](https://www.korail.com/ticket/train/stationGuide/station/view?stationSeq=10282183)에서도 확인할 수 있습니다.

나머지 구간의 고저차, 캔트, 실제 분기기와 교량의 개별 형식은 현장 자료가 더 필요합니다. 이번 높이와 경사 연결 위치는 실제 철도의 측량값을 재현한 것이 아닙니다. 교량 상판 폭과 교각 높이는 현재 게임 모델에 맞춘 값이고, 터널 진입점은 지도 선형과 직선화된 승강장 진입부 사이에서 오차가 생길 수 있습니다.

### Scene 화면과 Play 화면의 선형

기존 저장 씬은 직선 원본 배치이고 Play에서 지도 경로로 변형했기 때문에 편집 화면에 큰 곡선이 보이지 않았습니다. 이제 `Oido_Run`을 열면 Scene 화면 왼쪽 위에 **실제 노선 미리보기**가 표시됩니다. **구간**에서 역 사이를 고르고 **구간 보기**를 누르면 곡선·레일·침목·전차선·역·배경을 같은 경로에서 볼 수 있습니다. 변경 후에는 **새로고침**을 누를 수 있고, 선형 에셋 수정과 Undo/Redo에는 미리보기가 갱신됩니다.

미리보기는 선택 구간만 생성합니다. **Tools → Line 4 → Preview mapped route in Scene**으로 곡선 화면을 열고, **Show original straight layout**으로 원본 배치를 볼 수 있습니다. Play 진입·스크립트 리로드·씬 닫기 전에 임시 메시를 제거하고 원래 Scene 표시 상태를 복원합니다. 미리보기를 씬·빌드에 저장하지 않으며 실제 운행은 기존 런타임 생성기를 사용합니다. Scene 조명과 게임 카메라의 후처리 설정에 따른 색감 차이는 별개입니다.

`RouteSceneGeometry.cs`가 편집 미리보기와 주행의 배경 변형을 공유하고, `Editor/RouteScenePreview.cs`가 구간 선택·원본 표시·임시 객체 수명을 관리합니다. **Check Scene preview** 검사는 오이도–정왕의 큰 방향 전환, 초지–고잔 고가 구간, 주행용 청크와의 일치, 원본 메시·좌표·활성 상태·숨김 상태·저장 씬·수정 표시의 보존을 확인합니다. 결과는 `Library/VisualQuality/ScenePreview.txt`에 기록합니다. 수정 전 파일은 `Backups/ScenePreview_20261121/BeforeScenePreview.zip`에 보관했습니다.

## 3. Blender 관련 파일

| 파일 | 용도 |
| --- | --- |
| [Line4_Sliding.fbx](Assets/Blender/Line4_Sliding.fbx) | 오이도–진접 씬의 10량 열차 모델. 출입문 개폐에 사용하는 블렌드 셰이프 포함 |
| [Line4_Unity.fbx](Assets/Blender/Line4_Unity.fbx) | 3개 역 씬의 열차 모델 |
| [Line4_Palette.png](Assets/Blender/Line4_Palette.png) | 두 열차 모델의 Unity 재질에 쓰는 색상 텍스처 |
| [Untitled.blend](Assets/Blender/Untitled.blend) | 선로 원본. Blender의 Scripting 작업 공간에서 `Text` 블록에 생성 코드가 있음 |
| [RailwayModule.fbx](Assets/Blender/RailwayModule.fbx) | 원본 코드로 만든 40m 직선 복선 모듈. 3개 역 씬과 에디터의 기본 환경에 사용 |

### BlenderUpgrade 오이도~범계

`Oido_Run`의 `BlenderUpgrade - Oido to Beomgye`에는 원본 FBX와 양방향 주행 경로가 배치돼 있습니다. [RouteChain.json](Assets/BlenderUpgrade/RouteChain.json)은 수리산 이후 산본~금정 통합본과 금정~범계 연결본을 잇습니다. 금정역 임시 승강장 부품은 기존 씬 인스턴스에서 비활성화하고, 범계의 평촌 방향 접속점부터 매핑된 선로를 이어 사용합니다.

### 초지·고잔·중앙역 모델

`Oido_Run`에 추가한 세 역은 `Oido - Geumjeong` 아래 `452 CHOJI`, `451 GOJAN`, `450 JUNGANG`의 `Imported station model`에 배치했습니다. 게임용 FBX는 [AnsanLineStations](Assets/Blender/AnsanLineStations)에 있습니다.

| 역 | 원본 | 게임용 메시 수 | 삼각형 수 |
| --- | --- | --- | --- |
| 초지 | `Assets/Blender/Line4_Choji_v1.blend` | 11 | 120,404 |
| 고잔 | `Assets/Blender/Line4_Gojan_v1.fbx` | 11 | 168,703 |
| 중앙 | `Assets/Blender/Line4_Jungang_v1.fbx` | 11 | 127,832 |

[ExportStationModels.py](Assets/Blender/AnsanLineStations/Editor/ExportStationModels.py)는 원본을 읽어 게임용 사본을 만듭니다. 원본의 중복 선로·전차선·주변 배경을 제외하고, 고정 구조물은 약 40m 구역별 메시로 묶습니다. 선로 기준 승강장 상면 높이 1.265m와 복선 중심 0m/5.3m에 맞추고, 운행 씬의 열차 출입문 40개에 스크린도어와 문틀 간격을 맞춥니다. Play 중에는 위의 고가 높이가 더해져 하부 기둥과 대합실이 지면 위에 배치됩니다. 이 보정은 현재 게임 규격을 위한 것으로 실제 역의 측량 치수를 검증한 값은 아닙니다.

Blender에서 다시 내보내려면 `blender --background --disable-autoexec --python Assets/Blender/AnsanLineStations/Editor/ExportStationModels.py`를 프로젝트 폴더에서 실행합니다. Unity 임포트가 끝나면 **Tools → Line 4 → Apply Choji Gojan Jungang stations**로 씬에 다시 연결합니다. [StationModelSetup.cs](Assets/Script/OidoLine4/Editor/StationModelSetup.cs)가 배치·재질·정차 표지·스크린도어를 연결하고, [StationModelVisibility.cs](Assets/Script/OidoLine4/StationModelVisibility.cs)가 역에 접근할 때 모델을 표시합니다. 메시 결합과 원거리 숨김을 적용했으며 실제 FPS는 실행 기기의 Profiler로 확인해야 합니다.

프로젝트를 공유할 때는 `Assets`, `Packages`, `ProjectSettings`를 함께 사용하세요. 씬은 `.meta` 파일의 GUID로 에셋을 참조하고, 씬 생성 코드에도 일부 에셋 경로가 지정되어 있습니다.

## 4. 그래픽과 메시 연결 개선

작업 전 전체 `Assets`, `Packages`, `ProjectSettings`, README를 `Backups/VisualUpgrade_20261120/Project.zip`에 보관했습니다. 압축에는 5,329개 항목이 있고, 같은 폴더의 `preserved-files.json`에는 열차 FBX·주행 코드·노선 데이터의 SHA-256을 기록했습니다. 백업을 별도 폴더에 풀어 수정 전 프로젝트를 열 수 있습니다.

분석에서 확인한 문제는 넓은 지형과 도로의 서로 다른 높이·샘플링, UV가 없는 절차적 선로, 곡선 변형 후 원본 노멀을 재계산하면서 생기는 음영 변화, 상가와 함께 이동하던 보도, 열차 위치 중심의 거친 컬링이었습니다.

- `RouteSurfaceLayout.cs`가 도로·지형의 공통 높이와 경계를 정합니다. 역 모델의 외곽을 확인해 배경 도로와 상가의 간격을 부드럽게 조정합니다. 이것은 게임 배경의 충돌 회피이며 실제 도로의 측량 좌표가 아닙니다.
- 상가 생성기는 건물과 보도·가로수·가로등·주차 차량을 별도 메시로 만듭니다. 차도는 블록 사이 골목과 역 사이 경계까지 연속 생성합니다. 지형은 도로 기초의 안쪽 경계에 맞추고 고가 선로 아래에서는 지면에 유지합니다.
- `RouteMeshSampling.cs`의 공통 거리 격자와 `SceneryWarp.cs`의 삼각형 분할로 곡선을 표현합니다. UV와 원본 노멀·버텍스 색을 보간하며, 변형의 미분으로 노멀을 변환합니다. 선로·시설물 UV는 미터 단위이며 표면 재질의 입자도 월드 미터를 기준으로 합니다.
- `RouteVisualStyle.asset`에서 노반·자갈·레일·침목·초지·아스팔트·보도 재질을 관리합니다. Built-In 렌더 파이프라인을 유지하며, `RouteImageGrade.cs`가 밝은 면의 하이라이트를 완만하게 줄입니다. 기존 열차 재질과 텍스처는 교체하지 않습니다.
- 건물에는 실루엣을 유지하는 단순 메시 LOD를 추가합니다. 지형과 연속 차도는 이 LOD로 숨기지 않습니다. `RouteStationVisibility.cs`는 카메라와 역의 실제 렌더링 영역을 기준으로 멀리 있는 역을 숨깁니다.
- 같은 노선 거리의 변형 프레임을 재사용하고, 변형이 끝난 메시의 CPU 사본을 해제합니다. 전차선은 전체 노선에 한꺼번에 생성하지 않고 카메라 주변 100m 청크로 생성·해제합니다. 고가 하부 지면은 도로 경계까지 완만하게 연결해 중복 지면의 긴 단차를 없앴습니다.

### 제공된 전차선

`Assets/Blender/Catenary/line4_catenary_detail_100m.fbx.bytes`는 제공된 FBX 원본 바이트입니다. 원본의 이름/클래스 메타데이터가 일반 FBX 임포터와 맞지 않아 `NormalizeFbxNames.py`에서 형상 배열을 비교·검증한 뒤 Blender의 표준 내보내기로 `Line4_Catenary_100m_Unity.fbx`를 만들었습니다. 다운로드 폴더의 원본은 수정하지 않습니다.

`CatenarySetup.cs`는 이 모델의 전주, 브래킷, 애자, 전차선, 조가선, 드로퍼와 재질을 게임용 메시로 정리합니다. 복선 중심 간격 5.3m, 기존 게임의 접촉선 높이 5.67m와 기초 높이에 맞춰 보정합니다. 100m 모듈 끝의 중복 지지물을 제거하고, 곡선·경사에서는 가선을 분할해 같은 선로 프레임으로 변형합니다. 먼 거리 LOD는 볼트·작은 클램프 등의 형상을 줄이고 가선과 지지물의 연속성은 유지합니다. 승강장에서는 모델과의 간섭을 피하려고 가선 부분을 사용하고, 지상 전주를 지하 터널 안에 배치하지 않습니다.

재적용 메뉴는 **Tools → Line 4 → Apply coherent route graphics**, 전차선만 적용할 때는 **Apply supplied catenary**입니다. 전체 재적용은 절차적으로 생성한 상가·도로 메시를 다시 만듭니다. 역·열차 원본 모델과 기존 노선 좌표를 대상으로 한 작업이 아닙니다. 검사 메뉴는 **Check route surface continuity**이며 결과는 `Library/VisualQuality/Geometry.txt`에 기록합니다.

### 철도 시설 참고 범위

| 요소 | 확인한 배치 원칙 | 현재 적용 범위 |
| --- | --- | --- |
| 가공 전차선 | 전차선·조가선·행거·지지물의 연결, 팬터그래프 접촉 범위 유지 | 제공된 100m 모델 사용. 개별 전주의 실제 현장 좌표와 가선 장력은 미검증 |
| 편위 | 일반 구간에서는 궤도 중심에 대한 좌우 편위를 고려 | 업로드 모델의 형상을 우선하며 실제 안산선의 개소별 편위라고 주장하지 않음 |
| 울타리·방호시설 | 외부인의 선로 진입 가능 지점에 방호시설 필요 | 기존 게임의 울타리를 유지. 확인되지 않은 새 방음벽 구간은 추가하지 않음 |
| 배수 | 노반·정거장 배수는 집수와 유출 경로가 이어져야 함 | 기존 보도 연석 유지. 현장 위치가 확인되지 않은 철도 측구·방류구는 추가하지 않음 |

참고 자료는 [국가철도공단 건설기준 체계](https://www.kr.or.kr/sub/info.do?m=04130101), [철도시설의 기술기준](https://www.law.go.kr/admRulLsInfoP.do?admRulSeq=2100000255506&chrClsCd=010202), [정거장 설계기준 KDS 47 10 75](https://www.kcsc.re.kr/standardCode/viewer/KDS%2047%2010%2075%3A2021-04-12), [수인분당선·안산선 방음벽 개량 자료](https://www.kr.or.kr/boardCnts/view.do?boardID=52&boardSeq=1120314)입니다. 일반 기준과 안산선의 실제 개소별 시공 형식은 구분합니다. 개별 시설물의 측량·준공도면은 현재 프로젝트에 없습니다.

### 변경 파일과 검증 결과 — 2026-11-21

| 주요 경로 | 변경 내용 |
| --- | --- |
| `Assets/Script/OidoLine4/RouteSurfaceLayout.cs`, `RouteMeshSampling.cs` | 지면·도로 경계와 공통 거리 격자 |
| 같은 폴더의 `RailwayTrack.cs`, `RailwayCorridor.cs`, `OidoStationTracks.cs` | 연속 선로·차도·지면, 미터 UV, 전차선 청크와 LOD |
| `CurveRoute.cs`, `SceneryWarp.cs`, `TrackAlignment.cs` | 원본 노멀 보존, 곡선 분할, 배경 변형 프레임 캐시. 운행 선형과 속도 제한 계산은 유지 |
| `CatenaryMesh.cs`, `CatenaryProfile.cs`, `Editor/CatenarySetup.cs` | 제공된 전차선의 임포트·보정·곡선 배치 |
| `RouteVisualStyle.cs`, `RouteImageGrade.cs`, `RouteAtmosphere.cs`, `RouteStationVisibility.cs` | 재질·톤 조정·그림자·역 컬링 |
| `Assets/StationShops/Editor/StationShopBuilder.cs`, `StreetMesh.cs`, `StreetDetail.cs`, `Assets/StationShops/RouteStreetVisibility.cs` | 건물과 보도 분리, 건물 LOD, 카메라 기준 가시 영역 보완 |
| `Assets/Resources/RouteMaterials`, `RouteVisualStyle.asset`, `Line4Catenary.asset`, 새 표면 셰이더 | 공유 재질과 전차선 프로필 |
| `Assets/Blender/Catenary`, `Assets/StationShops/Blocks`, `Assets/Scene/Oido_Run.unity` | 원본 보관·게임용 전차선, 재생성한 배경 메시와 저장된 운행 씬 |
| `Editor/VisualSetup.cs`, `Assets/StationShops/Editor/VisualGeometryCheck.cs`, `VisualQualityReview.cs` | 적용 메뉴, 메시 연결 검사, 실제 실행 화면·승하차 검사 |

Unity 6000.6.8f1, RTX 3060 환경에서 다음을 확인했습니다.

- 51개 정차 접근부, 지도 선형·구조 경계, 고가 높이, 오이도 4선 검사 통과. 검사한 청크의 레일 경계 최대 오차 0.004mm, UV·노멀 경계 오차 0. 제공된 전차선·조가선의 100m 모듈 양 끝 횡단면도 검사해 위치 오차 0.000mm를 확인했습니다.
- 오이도, 곡선, 초지–고잔 사이, 고잔에서 실제 게임 프레임을 진행한 뒤 촬영했습니다. 메시 정점으로 확인한 도로 기초와 지면 경계 오차는 최대 1.38mm였습니다. 야간 운전석 화면도 확인했습니다.
- 오이도·고잔·중앙의 승하차 상태 전환, 스크린도어 슬라이드와 원위치 복귀, 열차 10량의 30개 LOD 출입문 연결 검사 통과.
- 같은 네 지점의 활성 MeshRenderer 수는 기존 2,321–2,387개에서 396–548개로 줄었습니다. 안정된 프레임에서 에디터 FPS는 약 216–235였고, 에디터 할당 메모리는 약 3.9GB였습니다. 이 수치는 플레이어 빌드의 프레임 보장이 아니며, 전후 FPS의 실행 조건도 완전히 같지 않습니다.
- 열차 FBX와 정차표·지도 좌표·구조·높이 데이터의 해시를 백업과 대조했습니다. 주행 코드는 작업 중 사용자 커밋에 반영된 최고속도 100km/h 버전을 유지하며 이번 그래픽 수정으로 변경하지 않았습니다. 제공된 FBX 원본 바이트의 SHA-256도 다운로드 원본과 같습니다.

수치 결과는 `Library/VisualQuality/Geometry.txt`, 실행 결과는 `After.txt`, 전후 비교 화면은 같은 폴더의 `Before*.png`, `After*.png`에 있습니다. `Library`는 재생성 가능한 로컬 검증 자료이므로 Git으로 공유되지 않습니다.

현재 노선 평면 데이터는 유지했습니다. 실제 전주 간격·개별 위치, 가선 장력·분기 가선, 측구·방음벽의 개소별 형식과 실제 지형 측량은 아직 일치 여부를 확인하지 못했습니다. 배경 도로·건물은 절차적 배경이고 상용 수준의 현장 재현을 완료한 상태가 아닙니다. 전체 배경을 실행 시작 때 변형하는 구조 때문에 초기 로딩과 메모리 부담이 남아 있으며, 장거리 연속 주행 및 플레이어 빌드 Profiler 검증도 추가로 필요합니다.

## 5. 오이도–상록수 9개 역 건축 개선

수정 전 전체 프로젝트를 `Backups/StationArchitecture_20261121/ProjectBefore.zip`에 보관했습니다(11,858개 파일). `protected-files.json`과 `original-model-hashes.json`에는 운행 코드·선로·높이 데이터와 Blender 원본의 해시를 기록했습니다.

현재 씬과 원본을 조사하니 한대앞·상록수 FBX가 씬에 연결되지 않았고, 정왕 게임용 사본은 하부 맞이방 높이가 압축돼 있었습니다. 안산 원본의 하부 맞이방은 공식 안내도의 상하 관계와 반대였습니다. 기존 모델과 절차적 승강장·스크린도어도 함께 남아 있어, 교체 시 렌더링 중복과 문 연결을 함께 확인해야 했습니다.

| 역 | 공식 자료의 상하 관계 | 이번 건축 작업의 기준 |
| --- | --- | --- |
| 오이도 | 1F 승강장 위 상부 맞이방. 공식 그림의 2F와 편의시설 데이터의 3F 표기가 충돌 | 기존 흰 패널·청록 유리 탑 모델 유지. 정확한 층 번호를 새로 단정하지 않음. 움직이는 스크린도어 메시 결합과 접합부·재질 보완 |
| 정왕 | 1F 맞이방 / 2F 승강장 | 붉은 철골·원형 기둥·곡선 지붕을 유지하고 압축된 하부를 원본 비례로 복원 |
| 신길온천 | 1F 승강장 / 2F 맞이방 | 밝은 외벽·중앙 아치 유리·상부 연결 맞이방. 승강장 하부 기초와 기둥 접합부 보완 |
| 안산 | 1F 승강장 / 2F 맞이방 | 잘못된 하부 맞이방 제외. 기존 승강장·지붕·벽돌 본관을 재사용하고 상부 연결 맞이방과 두 계단을 연결 |
| 초지 | 1F 맞이방 / 2F 4호선·수인분당 승강장 | 기존 고가 높이와 하부 기둥 유지. 청록 철골·금속 지붕과 접합부 보완. 서해선의 지하 시설은 지상에 추가하지 않음 |
| 고잔 | 1F 맞이방 / 2F 승강장 | 고가 하부 공간과 밝은 판재 외벽·녹색 띠창 모델 유지. 재질·연결부·LOD 보완 |
| 중앙 | 1F 맞이방 / 2F 승강장 | 청록 철골, 금속 지붕과 곡면 채광부의 조합을 유지. 지붕 전체를 투명 온실로 표현하지 않음 |
| 한대앞 | 1F 승강장 / 2F 맞이방 | 기존 미연결 FBX를 운행 씬에 연결. 적갈색 본관·상부 통로를 유지하고 T02의 40개 문쌍을 연결 |
| 상록수 | 1F 맞이방 / 2F 승강장 | 기존 미연결 FBX를 연결하고 하부 맞이방을 드러냄. 금속 지붕·채광창·측면 창열을 유지. T03의 40개 문쌍만 운행 문으로 사용 |

층별 근거는 레일포털 공식 이용안내도입니다: [오이도](https://station.kric.go.kr/hc/ext/images/visual/handicapped/cnv/KR/KR_4_0433.png), [정왕](https://station.kric.go.kr/hc/ext/images/visual/handicapped/cnv/KR/KR_4_0510.png), [신길온천](https://station.kric.go.kr/hc/ext/images/visual/handicapped/cnv/KR/KR_4_0352.png), [안산](https://station.kric.go.kr/hc/ext/images/visual/handicapped/cnv/KR/KR_4_0388.png), [초지](https://station.kric.go.kr/hc/ext/images/visual/handicapped/cnv/KR/KR_4_0559.png), [고잔](https://station.kric.go.kr/hc/ext/images/visual/handicapped/cnv/KR/KR_4_0049.png), [중앙](https://station.kric.go.kr/hc/ext/images/visual/handicapped/cnv/KR/KR_4_0529.png), [한대앞](https://station.kric.go.kr/hc/ext/images/visual/handicapped/cnv/KR/KR_4_0586.png), [상록수](https://station.kric.go.kr/hc/ext/images/visual/handicapped/cnv/KR/KR_4_0275.png). 안내도는 공간 관계의 근거이며 실측 치수를 제공하지 않습니다.

직접 관찰한 사진은 [오이도 2006 외관](https://commons.wikimedia.org/wiki/File:Oido_Station.jpg), [정왕 2020 승강장](https://commons.wikimedia.org/wiki/File:20200925_정왕역_승강장.jpg), [신길온천 2024 외관](https://commons.wikimedia.org/wiki/File:Singiloncheon_Station_Exit_1_20240719_(1).jpg), [안산 2014 외관](https://commons.wikimedia.org/wiki/File:Ansan_fall_2014_06.JPG), [초지 2026 승강장](https://commons.wikimedia.org/wiki/File:20260429_4호선_수인분당선_초지역_승강장.jpg), [고잔 2023 출구](https://commons.wikimedia.org/wiki/File:230909_고잔역_1번_출구.jpg), [중앙 2026 승강장](https://commons.wikimedia.org/wiki/File:20260708_중앙역_승강장.jpg), [한대앞 2023 외관](https://commons.wikimedia.org/wiki/File:230903_한대앞역.jpg), [상록수 2023 승강장](https://commons.wikimedia.org/wiki/File:230903_상록수역.jpg)입니다. 오래된 사진의 간판·시설을 현재 상태로 단정하지 않았고, 사진을 게임 텍스처로 사용하지 않았습니다. 중앙은 미사용 승강장 사진을 주 승강장의 기준으로 사용하지 않았습니다.

### 구현과 자료의 한계

`Assets/Blender/StationArchitecture/Editor/ExportStations.py`는 원본을 저장하지 않고 게임용 사본을 만듭니다. 승강장 top 1.265m와 기존 열차의 40개 출입문 위치에 맞추며, 높이는 기본적으로 평행이동합니다. 한대앞의 6량 보조 승강장과 상록수의 다른 선로 문을 운행 문에 섞지 않습니다. 안산의 잘못된 하부 맞이방은 제외하며, 벽돌 본관의 게임용 층고 복원은 `ExportAnsanBrick.py`에 분리했습니다.

`StationArchitectureSetup.cs`가 역마다 새 건축을 연결하고 기존 중복 렌더러를 끕니다. 정적 메시를 40m 구간 LOD로 나누고, 반복 재질을 공유합니다. `StationStructureMesh.cs`는 실제 I단면·원기둥·거셋·접합판을 만들고, `StationArchitectureSurface.shader`는 미터 UV의 타일·벽돌·금속판 패턴을 사용합니다. 기존 이미지 간판은 원본 텍스처와 UV를 유지합니다. 새 Mesh Collider는 추가하지 않습니다.

선로 좌표와 승강장 높이를 바꾸지 않기 위해 `StationGroundProfile.asset`은 **렌더링 지면 기준만** 조정합니다. 정왕 약 −5.515m, 상록수 약 −3.415m는 원본 모델의 상대 구조를 게임 선로에 맞춘 좌표값이며 실제 해발고도·측량 층고가 아닙니다. 지면과 기존 도로·건물을 같은 기준으로 재생성하고, 지지물이 필요한 구간과 맞이방 하부의 열린 공간을 구분합니다.

안산의 상부 연결 바닥 7.2m, 계단 폭·보 단면·접합판·기둥 간격은 게임 모델과 열차·전차선 여유에 맞춘 근사치입니다. 확인되지 않은 새 출입구·엘리베이터를 임의로 추가하지 않았습니다. 실제 층고, 모든 계단·에스컬레이터·엘리베이터의 정확한 좌표, 구조 부재의 실측 단면과 최근 보수 상태는 여전히 확인이 필요합니다. 이 작업은 상용 시뮬레이터 수준을 목표로 한 개선이며 현장 재현을 완료했다고 보증하지 않습니다.

검증 자료는 `Library/StationArchitectureReview/`에 있습니다. `Before/`와 `After/`는 각 역의 외부·하부/1층·승강장·운전실 네 시점이며, 같은 폴더의 텍스트 보고서에 1920×1080 조건의 성능과 구조 검사 결과를 기록합니다. 에디터 측정과 독립 플레이어 빌드 성능은 구분해야 합니다.

화면 검사에서 추가로 발견한 문제도 게임용 사본에서 수정했습니다. 곡선 변형 후 LOD 기준점이 원래 위치에 남던 문제는 `CurveRoute.cs`와 `RouteScenePreview.cs`에서 경계를 다시 계산해 해결했습니다. 한대앞 육교는 `Road_`로 시작하는 이름 때문에 배경 도로와 함께 제외돼 난간만 남았으므로, `Road_Footbridge_`의 바닥·기둥·계단·덮개를 건축으로 보존하도록 바꿨습니다.

오이도는 움직이는 문 외에도 반대편 고정 문짝 80개를 한 메시로 결합했습니다. 문짝 원본과 기존 참조는 보존하고 중복 렌더링만 끕니다. 한대앞 육교와 오이도 문짝을 다시 연결할 때 주변 도시 배치를 바꾸지 않도록 `RefreshHandaeapAndOido()`를 별도 갱신 경로로 제공합니다.

Blender의 절차적 색 입력은 FBX 임포트 시 흰색으로 손실되는 경우가 있었습니다. `ExportMaterialPalette.py`가 원본 5개에서 82개 기본색을 별도 `StationMaterialPalette.json`으로 추출합니다. 같은 이름의 팔레트 색 충돌은 없었습니다. 이 팔레트로 흰색이 된 벽돌·콘크리트·바닥·점자블록 등 공유 재질 11개를 복원했습니다. FBX만 제공된 역에도 같은 이름의 공통 팔레트를 적용하며, 현장에서 측정한 색이나 원본 절차적 노드 전체를 재현한 값은 아닙니다. 이미지 간판의 텍스처와 투명 유리의 알파는 유지합니다.

### 주요 변경 파일

| 경로 | 역할 |
| --- | --- |
| `Assets/Blender/StationArchitecture/Editor/ExportStations.py` | 원본 보존, 8개 역 게임용 FBX·40m LOD·활성 선로 문 분리 |
| 같은 폴더의 `ExportAnsanBrick.py`, `ExportMaterialPalette.py` | 안산 본관 게임용 층고 보정, 원본 재질 기본색 추출 |
| `Assets/Blender/StationArchitecture/*.fbx`, `StationArchitectureExport.json`, `StationMaterialPalette.json` | 8개 역과 안산 본관 사본, 측정·선택 규칙·팔레트 |
| `Assets/Script/OidoLine4/Editor/StationArchitectureSetup.cs`, `StationStructureMesh.cs`, `AnsanUpperConcourse.cs` | 씬 연결, I형 보·원기둥·접합부·기초, 안산 연결 통로·계단 |
| `Assets/Script/OidoLine4/StationGroundProfile.cs`, `StationArchitectureInfo.cs` | 렌더링 지면 기준과 공식 층 관계·자료 링크 |
| `Assets/Resources/StationGroundProfile.asset`, `StationArchitectureSurface.shader` | 역별 지면 기준과 미터 단위 표면 재질 |
| `Assets/Script/OidoLine4/RouteSurfaceLayout.cs`, `RailwayCorridor.cs` | 도로·지면 기준 연결, 정왕·상록수 하부 공간과 주변 노반 연결 |
| `Assets/Script/OidoLine4/CurveRoute.cs`, `Editor/RouteScenePreview.cs` | 곡선 변형 후 LOD 경계와 편집/실행 미리보기 일치 |
| `Assets/OidoLine4/StationArchitecture/Materials`, `Meshes` | 게임용 공유 재질과 UV·연결부·결합 메시 |
| `Assets/Scene/Oido_Run.unity`, `Assets/StationShops/Blocks` | 실제 저장된 운행 씬과 공통 지면 기준에 맞춘 기존 배경 |
| `Assets/Script/OidoLine4/Editor/StationArchitectureVerification.cs`, `Assets/StationShops/Editor/StationArchitectureReview.cs` | 원본 보호·중복·문 연결·LOD 검사, 36개 시점 촬영 |

### 최종 검증 결과

Unity **6000.6.8f1 / RTX 3060 / 1920×1080 RenderTexture / 낮·맑음** 조건의 배치 에디터에서 9개 역 × 4개 시점을 촬영하고 실제 프레임을 진행했습니다. 각 시점은 준비 프레임 뒤 최소 60프레임·0.8초 이상을 측정했습니다. 측정된 구간 평균 FPS의 범위는 **91.9–145.9**, 에디터 할당 메모리는 **3,821–3,922MB**였습니다. 순간 최저 FPS·1% low나 독립 플레이어 빌드의 성능을 나타내는 값은 아닙니다.

| 역 | 4개 시점의 평균 FPS 범위 | 활성 역 MeshRenderer 수 |
| --- | --- | --- |
| 오이도 | 121.6–145.9 | 24 |
| 정왕 | 106.7–125.0 | 24 |
| 신길온천 | 91.9–115.9 | 20 |
| 안산 | 105.3–123.6 | 32 |
| 초지 | 95.8–104.1 | 24 |
| 고잔 | 98.4–114.1 | 24 |
| 중앙 | 110.5–123.0 | 24 |
| 한대앞 | 99.8–125.8 | 24 |
| 상록수 | 103.9–111.8 | 24 |

활성 역 렌더러 수는 열차·도시·선로를 제외한 역 루트의 값이며 실제 드로콜 수와 다릅니다. 오이도의 전체 검사 대상 메시 렌더러는 126개에서 47개, 실행 중 활성 역 렌더러는 103개에서 24개로 줄었습니다. 오이도의 기존 Compact 전체에 별도 원거리 메시 LOD를 새로 만든 것은 아니며, 기존 역 단위 컬링과 문 메시 결합을 적용했습니다. 나머지 8개 역은 40m 정적 메시의 근거리·원거리 LOD 쌍을 사용합니다.

- 9개 역의 새 건축 루트·공식 자료 메타데이터·스크린도어 바인딩 검사 통과. 한대앞·상록수의 운행 문도 각각 T02·T03에만 연결됩니다.
- 기존 중복 건축 렌더링, 머티리얼/서브메시 수, 셰이더 지원·컴파일, 새 메시 UV·노멀, 임포트 기준점 검사 통과. 새 건축에는 Collider를 추가하지 않았습니다.
- Play에 편집용 미리보기가 남지 않았고, 곡선 변형 뒤 LOD 기준점과 렌더러 경계의 일치 검사 통과. 9개 역의 스크린도어를 75% 열었을 때 0.66m 이동하고 원위치로 복귀하는 검사도 통과했습니다.
- 보호 대상 열차 FBX·주행 코드·정차표·평면/높이 데이터와 원본 Blender/FBX 18개의 해시 검사 통과. 운행 씬은 새 건축 연결을 위해 저장했습니다.
- Python 내보내기 스크립트 구문 검사와 코드 공백 검사 통과. 검증 중 발견한 갱신 도구의 삭제된 오브젝트 참조 오류를 수정하고 최종 전체 실행을 다시 통과했습니다.

`Library/StationArchitectureReview/index.html`에서 역·시점을 선택해 변경 전후를 볼 수 있습니다. `Performance.csv`, `After.txt`, `Verification.txt`에 수치를 남겼습니다. 외부 촬영은 가림을 피하도록 조정했으므로 전후 위치가 완전히 같지 않으며, CSV를 엄밀한 동일 시점 성능 비교로 해석하면 안 됩니다. `Library` 자료는 로컬 검증 결과여서 Git으로 공유되지 않습니다.

남은 시각적 보완도 확인했습니다. 원본에 결합된 일부 3D 간판 글자는 좌우 반전돼 보이고, 정왕 출입구 앞 노면 표시 등 얇게 겹친 면에서는 간섭 무늬가 남습니다. 역사 하부·승강장·통로의 연결 개선과 구분되는 후속 표면/간판 보정 항목입니다. 역별 실제 층고·출입 동선의 정확한 치수, 플랫폼 지붕의 모든 부재 형상과 현재 보수 상태는 검증되지 않았습니다. 초기 맵 변형 로딩과 메모리, 장거리 연속 주행 및 플레이어 빌드 Profiler 검사도 남아 있습니다.

## 6. 신규 오이도·정왕·신길온천 모델과 신길온천–안산 선로

`OidoStation_Precision_v1.fbx`, `JeongwangStation_Precision_v1_SignFix.fbx`, `SingilOncheonStation_Precision_v1.fbx`, `Line4_Ansan_Singil_Route_v1.fbx`를 적용했습니다. `ExportPrecisionRoute.py`는 원본에서 정차 표지, 승강장, 문짝, 레일 단면을 읽어 `Assets/Blender/StationArchitecture/Precision/`에 게임용 사본을 만들고 원본 해시를 검사합니다. 같은 내용의 ` 1.fbx` 사본은 보관했습니다. `Backups/PrecisionRoute_20261123/Before.zip`에 교체 전 씬·코드·노선 설정과 원본을 저장했습니다.

운행 선로는 오이도 T04, 정왕 T01, 신길온천 T02입니다. 오이도는 오른쪽 승강장에 맞춰 열차 문과 승객 동선을 연결했습니다. 정차 위치에서 기존 차량 40개 출입문에 대응하도록 스크린도어 위치를 보정했습니다. 오이도와 신길온천의 추가 두 선로도 모델에 맞췄습니다. FBX가 참조하지만 프로젝트에서 누락된 간판 아틀라스는 기존 역명 표지로 일부 대체했습니다.

신길온천–안산은 T02의 레일 중심을 추출해 주행 경로로 사용합니다. 역 사이 약 1.92km에서 공급된 레일·침목·도상을 렌더링합니다. 반대편 레일은 기존 노선의 5.3m 선간 거리에 맞췄습니다. 안산 진입 높이는 파일 기준 약 3.6m 올라가고, 그 뒤 노선은 안산 접점 기준으로 회전·이동해 연결됩니다. 이후 구간의 형상과 정차표를 재사용합니다. 안산 역사와 전차선은 기존 에셋을 사용하며, 통합 FBX의 주변 도시·도로는 이번 적용에서 제외했습니다.

씬과 노선 설정은 `Assets/Scene/Oido_Run.unity`, `Assets/Resources/OidoAlignment.asset`, `Line4PrecisionTrack.csv`, `Line4PrecisionRoute.json`에 저장돼 있습니다. 게임용 모델을 다시 내보낸 경우 Unity의 **Tools → Line 4 → Apply supplied precision stations and track**으로 연결을 갱신할 수 있습니다. 메뉴는 저장된 `Oido_Run`에서 사용합니다.

Unity 6000.6.8f1의 Play 모드에서 세 역과 안산을 외부·1층·승강장·운전실 시점으로 확인했습니다. 오이도에서 열차 오른쪽 문만 열리는지 검사하고, 기존에 연결된 아홉 역의 스크린도어 이동도 확인했습니다. 신길온천 출발부의 중복 지형이 침목을 덮는 문제를 제거한 뒤 양끝 접속부와 구간 중앙을 다시 촬영했습니다. 화면은 `Library/StationArchitectureReview/Precision/`, 실행 결과는 같은 상위 폴더의 `Precision.txt`에 있습니다.
