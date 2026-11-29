# 1단계 조작감 프로토타입 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 테스트 맵 한 판에서 걷기·대시·점프·경사로·스프링·내려찍기·쏘기와 따라가는 카메라가 설계대로 빠르고 손맛 좋게 동작하는 Unity 프로토타입을 만든다.

**Architecture:** 일반 C# 클래스 `PlayerMovement`가 상태와 속도를 계산하고, `KinematicMover`(몸)가 `Physics2D.BoxCast`로 부딪힘만 확인하며 실제로 옮긴다. `PlayerController`가 0.02초 물리 스텝마다 입력 → `PlayerMovement` → `KinematicMover` → 결과 반영 순서로 잇는다. 2.5D라서 물리는 z = 0 평면의 2D 물리이고, 3D 모델은 보이기만 한다. 임시 3D 도형·재질·프리팹·테스트 맵은 에디터 스크립트로 만들어 언제든 똑같이 다시 만들 수 있게 한다.

**Tech Stack:** Unity 6.3 LTS, Universal 3D 템플릿(URP), C#, Input System, 2D 물리(Physics2D), Unity Test Framework(NUnit), git(PC 안에서만)

**Spec:** `docs/superpowers/specs/2026-11-03-movement-prototype-design.md`(이하 "설계"). 작업 약속은 `docs/superpowers/2026-11-03-cloud-handoff.md`에 있다.

## Global Constraints

- Unity 6.3 LTS, Universal 3D 템플릿. 패키지는 Input System, Unity Test Framework(템플릿에 없으면 추가).
- 한 칸 = Unity 거리 1. 게임은 z = 0 평면에서 2D 물리로만 움직이고, 3D 모델(MeshRenderer)은 보이기만 한다. 3D 충돌체(Collider)는 쓰지 않는다.
- 카메라는 원근, 세로 시야각 `TestRangeBuilder.CameraFieldOfView`(시작 값 30°, Task 9에서 비교해 정함), z = 0 평면에서 세로 22.5칸이 보이는 거리.
- 캐릭터 충돌 상자 가로 0.75칸 × 세로 1.5칸. 플레이어 GameObject의 원점은 상자 가운데다.
- 고정 시간 간격 0.02초. 움직임 계산은 전부 FixedUpdate에서 한다. 캐릭터와 총알의 Rigidbody2D는 Interpolate.
- 레이어 `Ground`(6번), `Player`(7번), `Bullet`(8번). 부딪힘 검사는 `Ground`만 대상으로 한다.
- 네임스페이스 `Game`. 클래스·메서드는 PascalCase, private 필드는 `_camelCase`, 함수 이름은 동사로 시작한다. 이름은 영어, 주석은 한국어로 "왜"를 쓴다.
- 파일 하나에 형식 하나. 300줄이 넘으면 나눌지 검토한다.
- 숫자는 `MovementSettings`나 `[SerializeField]` 필드로 뺀다. 반복 횟수 같은 알고리즘 한계값은 이름 붙인 `const`로 둔다.
- Inspector 연결이 비어 있으면 에러 로그를 남기고 그 컴포넌트를 끈다(`enabled = false`).
- 기능마다 테스트를 먼저 쓴다: 실패 확인 → 구현 → 통과 확인.
- git은 PC 안에서만 쓴다. GitHub 같은 외부 저장소에 연결하거나 푸시하지 않는다. 커밋은 Task 하나가 끝날 때마다 한다.
- jazz2-native(GPL-3.0)는 동작 원리만 참고한다. 코드를 복사하거나 C#으로 옮기지 않는다.
- 원작 JJ2(Jazz Jackrabbit 2)의 이름·캐릭터·레벨·스프라이트·음악·화면 구성은 이름을 바꾸더라도 재현하지 않는다. 원작 게임 파일을 불러오는 기능도 만들지 않는다.
- 작업은 프로젝트 폴더 안에서만 한다.

## Review Focus

설계가 따로 말하지 않지만 실제로 부딪히기 쉬운 상황 다섯 가지다. 각 줄의 테스트는 맡은 Task에 들어 있다.

1. 블록 조각 여러 개 위를 대시로 달릴 때 이음새에 걸려 멈추면 안 된다 → Task 2 `DashingAcrossBlockSeams_NeverHitsWall`
2. 정확히 45°인 경사가 소수점 오차(45.0001° 등)로 벽이 되면 안 된다 → Task 8 `ExactFortyFiveDegreeSlope_IsWalkable`
3. 16:9가 아닌 화면(맥의 16:10 화면, 크기를 바꾼 에디터 Game 창)에서도 맵 밖이 보이면 안 된다 → Task 9 `ViewHalfExtents_FollowAspectRatio`와 직접 확인
4. 공중에서 벽 쪽을 누른 채 떨어질 때 벽에 붙어 멈추면 안 된다 → Task 2 `FallingWhilePressingIntoWall_SlidesDown`
5. 내려찍기 도중 맵 밖으로 떨어져 다시 시작할 때 내려찍기 상태(정지, 입력 무시, 쏘기 불가)가 남으면 안 된다 → Task 11 `ResetToAirborne_ClearsGroundPoundState`

---

## 계획에서 정한 것

설계가 구현 계획으로 미룬 것과, 계획을 쓰면서 정한 것이다.

| 항목 | 결정 | 이유 |
|---|---|---|
| 2.5D(2026-11-04 변경) | 물리·`PlayerMovement`·`KinematicMover`는 2D 그대로 두고 그래픽만 3D로 한다 | 움직임 설계와 테스트를 그대로 살리면서 3D 그래픽을 쓴다 |
| 임시 그림(설계 5.6) | 에디터 스크립트 `PlaceholderArtGenerator`가 단색 재질(URP Lit)과 쐐기 메시를 에셋으로 만든다. 상자는 Unity 기본 Cube 메시를 쓴다 | 모델링 도구가 없어도 되고, 크기와 모양이 설계와 정확히 맞는다 |
| 경사 충돌 모양(설계 7.4) | 쐐기 조각의 PolygonCollider2D에 정확한 꼭짓점을 넣는다. 쐐기 메시도 같은 꼭짓점 표(`SlopeShapes`)에서 만든다 | 직선이 정확하고, 보이는 모양과 충돌 모양이 어긋나지 않는다 |
| 맵 조각(설계 5.5) | 큰 직사각형(바닥 한 구간, 벽, 선반)은 상자 조각 하나를 늘려서 쓰고, 경사는 1칸짜리 쐐기 조각을 하나씩 놓는다 | 오브젝트 수가 100개 안팎으로 줄고, 합친 충돌 모양은 같다 |
| 프리팹과 테스트 맵 | 에디터 스크립트 `PrefabBuilder`·`TestRangeBuilder`로 만든다. Claude는 배치 모드(`-executeMethod`)로 실행한다 | 레이어·크기 실수를 막고 언제든 똑같이 다시 만들 수 있다. 다시 만들면 손으로 고친 내용이 지워지므로 손 편집 과제는 Task 13에 둔다 |
| 입력 모으기(설계 6.2, 9장) | Update에서 확인하는 대신 Input System의 `performed` 이벤트로 누른 순간을 모은다 | 목적(다음 FixedUpdate까지 놓치지 않기)은 같고 코드가 더 짧다 |
| 테스트에서 컴포넌트 설정 | 컴포넌트마다 `Configure(...)` 메서드를 둔다. 테스트는 비활성 GameObject에 붙여 설정한 뒤 활성화한다 | `Awake`의 연결 검사(설계 6.5)가 설정보다 먼저 돌지 않게 한다 |
| 이동량 계산 | 가로·세로 모두 (이전 속도 + 새 속도) ÷ 2 × dt | 세로는 설계 7.3의 Δy = v·dt + ½·a·dt²와 같은 값이다. 가로도 같은 식으로 맞춘다 |
| `PlayerShooter.Tick`(설계 6.2) | `Tick(wantsToFire, facing, origin, dt)`로 발사 기준 위치 `origin`을 더 받는다 | 이번 스텝의 실제 위치는 몸의 `Position`이다. `transform.position`은 화면용 보간 위치라서 다르다 |
| 카메라 계산 | 계산식은 정적 클래스 `CameraMath`로 빼서 EditMode로 테스트한다. 평면에서 보이는 크기는 설정한 세로 칸 수(22.5)와 카메라의 실제 화면 비율(`aspect`)로 구한다 | 기능마다 테스트를 먼저 쓴다는 약속을 지키고 Review Focus 3을 막는다 |
| 카메라(Task 6~8) | 원근 카메라를 잠시 플레이어의 자식으로 둔다. 시야각은 `TestRangeBuilder.CameraFieldOfView`(시작 값 30°)이고, 거리는 시야각에서 계산한다(30°면 약 42). Task 9에서 `CameraFollow`로 바꾼다 | 코드 없이도 플레이로 확인할 수 있다. 시야각 상수 하나를 씬과 테스트가 함께 써서, 시야각을 바꿔도 테스트가 깨지지 않는다 |
| 3D 기본 도형 | `GameObject.CreatePrimitive`가 붙이는 3D 충돌체(BoxCollider 등)는 바로 지운다 | 2D 물리만 쓰기로 했다. 3D 충돌체가 남으면 쓸데없는 물리 계산이 돌고 헷갈린다 |
| git 브랜치 | `main`에 첫 커밋(템플릿 + 문서) → `feature/movement-prototype`에서 Task마다 커밋 → 1단계가 끝나면 사용자 허락을 받고 `main`에 병합 | `main`에는 확인을 마친 상태만 남긴다 |
| 테스트 실행 | `tools/unity.sh`로 배치 모드 실행 | 에디터가 열려 있으면 같은 프로젝트를 배치 모드로 열 수 없다. Claude가 테스트를 돌리는 동안 에디터를 닫아 둔다 |
| Unity CLI(플러그인 `unity-cli`) | 열린 에디터를 조작하고 Game 창을 찍는 데 쓴다(2026-11-04 사용자 결정으로 도입). 테스트는 계속 `tools/unity.sh`로 돌린다 | 처음에는 실험 단계라 보류했다. 프로젝트의 `com.unity.pipeline` 패키지로 에디터를 연 채 Play·캡처를 할 수 있어 Task 7부터 과제에 쓴다. `unity test`도 배치 모드라 에디터를 닫아야 하는 점은 같다 |

## 파일 구조

설계 6.1을 따르고 아래를 더한다. 새 폴더는 파일이 처음 들어갈 때 만든다.

- `Assets/_Project/Editor/`: 에디터 전용 코드(어셈블리 `Game.Editor`, 네임스페이스 `Game.EditorTools`). `PlaceholderArtGenerator`, `PrefabBuilder`, `TestRangeBuilder`. 네임스페이스를 `Game.Editor`로 하지 않는 이유는 Unity의 `Editor` 클래스 이름과 부딪히기 때문이다.
- `Assets/_Project/Scripts/Player/MovementState.cs`: 움직임 상태 enum
- `Assets/_Project/Scripts/Camera/CameraMath.cs`: 카메라 계산식
- `Assets/_Project/Art/Placeholder/`: 생성한 단색 재질과 쐐기 메시
- `Assets/_Project/Prefabs/Blocks/`: 블록 조각 프리팹(상자 1종, 쐐기 10종)
- `Assets/_Project/Tests/EditMode/FakeBody.cs`: `PlayerMovement` 테스트용 가짜 몸
- `Assets/_Project/Tests/PlayMode/TestWorld.cs`, `FakeIntentSource.cs`: 몸 테스트용 지형·플레이어 만들기, 가짜 입력
- `tools/unity.sh`: 배치 모드로 테스트와 에디터 메서드를 실행한다
- `TestResults/`: 테스트 결과와 로그(git에 넣지 않음)

## Task마다 공통으로 하는 일

**시작 전:** Unity 에디터를 닫는다. 새로 만든 파일의 .meta는 다음 배치 모드 실행 때 Unity가 만든다.

**테스트 실행:**

```bash
tools/unity.sh test EditMode
tools/unity.sh test PlayMode
```

성공하면 종료 코드가 0이고, 마지막 줄의 `passed`가 1 이상이며 `failed=0`이다. 실패하면 실패한 테스트 이름과 메시지를, 컴파일 오류면 `error CS` 줄을 보여준다. 이 계획의 `Expected: failed=0`은 이 성공을 뜻한다.

**마무리(각 Task의 마지막 Step):**

1. 두 테스트 명령이 모두 성공(종료 코드 0, 통과한 테스트 1개 이상, `failed=0`)했는지 확인한다.
2. Claude가 새 파일마다 무슨 일을 하는지, 왜 그렇게 짰는지 채팅으로 설명한다.
3. 사용자가 Unity를 열어 플레이로 확인하고 그 Task의 **과제**를 한다. Play 전에 Hierarchy 창 맨 위의 씬 이름이 `TestRange`인지 확인한다. 이름 없는 빈 씬이 열려 있으면 Play해도 하늘만 보인다(2026-11-05 실제로 있었다). 그럴 때는 Project 창에서 `Assets/_Project/Scenes/TestRange`를 더블클릭해 연다. Task 7부터 과제에는 아래 "VS Code에서 게임 화면 보기"를 쓰는 부분이 함께 있다. 끝나면 에디터를 닫는다.
4. Claude가 `git diff`를 정리해(바뀐 파일, 핵심 변경, 봐 줄 곳) ChatGPT 리뷰용으로 준다. 사용자가 가져온 리뷰는 하나씩 검증해서 맞는 것만 반영하고, 테스트를 다시 돌린다.
5. `git status`로 새 파일의 .meta까지 들어갔는지 확인하고 커밋한다(PC 안에만). 메시지 제목은 영어, 본문은 한국어로 이유·영향·검증 결과를 쓴다.

**VS Code에서 게임 화면 보기(2026-11-05 사용자 요청, Task 7부터 과제에 둔다):** Unity 에디터를 연 채 VS Code 터미널(메뉴 Terminal > New Terminal)에서 친다. 프로젝트의 Pipeline 패키지(`com.unity.pipeline`)가 열린 에디터에 명령을 전한다. 화면을 대신 클릭하는 방식이 아니다.

```bash
unity status                                                 # State가 ready면 연결된다
unity command start                                          # Play 시작. stop은 끝내기, pause는 일시정지 켜고 끄기
unity command game_view --output-path Recordings/<이름>.png   # Game 창을 PNG로 저장한다
```

- 저장한 PNG는 VS Code 왼쪽 탐색기에서 누르면 열린다. 탭 하나를 오른쪽 끝으로 끌어 놓으면 두 장을 나란히 볼 수 있다.
- `Recordings/`는 `.gitignore`에 이미 있어 커밋되지 않는다. 폴더가 없으면 에디터가 만든다.
- Unity 창이 뒤에 있으면 `start` 직후 몇 초 동안 명령이 응답하지 않는다(Play에 들어가며 스크립트를 다시 불러오는 중). 잠시 뒤 다시 친다.
- `status`처럼 이름이 겹치는 명령은 `unity command "editor status"`처럼 묶음 이름을 붙인다. `unity command screenshot`은 예전 이름이라 `game_view`를 쓴다.
- 2026-11-05 확인: 편집 중·Play 중·일시정지 중·Unity 창이 뒤에 있을 때 모두 1280×720으로 찍혔다.

## Task 목록

| Task | 기능 | 플레이로 확인할 테스트 맵 구간 |
|---|---|---|
| 1 | 프로젝트 세팅 | 없음 |
| 2 | 몸: 평지·벽·천장·끼임·순간이동 | 없음 |
| 3 | 입력 | 없음 |
| 4 | `PlayerMovement`: 걷기·대시·낙하 | 없음 |
| 5 | PlayerController·맵 경계·맵 밖 낙하 | 없음 |
| 6 | 임시 3D 도형·프리팹·테스트 맵(첫 플레이) | 1, 2 |
| 7 | 점프 | 3, 7 |
| 8 | 경사로 | 4 |
| 9 | 카메라 | 전체 |
| 10 | 스프링 | 5 |
| 11 | 내려찍기 | 6 |
| 12 | 쏘기 | 8 |
| 13 | 손맛 다듬기와 1단계 마무리 | 전체 |

---

### Task 1: 프로젝트 세팅

전제: 사용자가 Unity Hub에서 Unity 6.3 LTS의 Universal 3D 템플릿으로 `SarshaDash` 프로젝트를 만들었고, 프로젝트 폴더 맨 위에 `docs/`가 있다(설계 6.1). Unity 에디터는 닫혀 있다.

**Files:**
- Create: `.gitignore`, `tools/unity.sh`, `tools/unity-selftest.sh`
- Create: `Assets/_Project/Tests/EditMode/Game.Tests.EditMode.asmdef`, `Assets/_Project/Tests/EditMode/ProjectSetupTests.cs`
- Create: `Assets/_Project/Tests/PlayMode/Game.Tests.PlayMode.asmdef`, `Assets/_Project/Tests/PlayMode/ProjectSetupTests.cs`
- Modify: `ProjectSettings/TagManager.asset`(레이어 6·7·8)

**Interfaces:**
- Produces: `tools/unity.sh test <EditMode|PlayMode>`, `tools/unity.sh run <네임스페이스.클래스.메서드>`, 레이어 `Ground`=6·`Player`=7·`Bullet`=8, 테스트 어셈블리 `Game.Tests.EditMode`·`Game.Tests.PlayMode`

- [x] **Step 1: git을 시작하고 템플릿과 문서를 main에 첫 커밋한다**

`.gitignore`는 GitHub의 Unity용 목록(https://github.com/github/gitignore/blob/main/Unity.gitignore)에 `.DS_Store`와 `TestResults/`를 더한다. 목록에 `*.slnx`가 없으면 그것도 더한다(Unity가 만드는 솔루션 파일).

```bash
git init -b main
git add -A
git status --short   # Library/, Temp/, Logs/, UserSettings/가 없어야 한다
git commit -m "chore: add Unity 6.3 Universal 3D project and design docs"
git switch -c feature/movement-prototype
```

- [x] **Step 2: `tools/unity.sh`를 만든다**

- 에디터 경로: `ProjectSettings/ProjectVersion.txt`의 `m_EditorVersion` 값으로 `/Applications/Unity/Hub/Editor/<버전>/Unity.app/Contents/MacOS/Unity`를 만든다. 환경 변수 `UNITY_EDITOR`가 있으면 그 경로를 쓴다.
- `test <플랫폼>`: 먼저 `TestResults/<플랫폼>.xml`과 `TestResults/<플랫폼>.log`를 지운다. 이전 실행의 결과를 이번 결과로 잘못 읽지 않기 위해서다. 그다음 `-batchmode -projectPath . -runTests -testPlatform <플랫폼> -assemblyNames Game.Tests.<플랫폼> -testResults TestResults/<플랫폼>.xml -logFile TestResults/<플랫폼>.log`로 실행한다. `-runTests`에는 `-quit`를 붙이지 않는다(붙이면 테스트가 돌지 않는다).
- 성공은 세 가지를 모두 만족할 때뿐이다: Unity 종료 코드가 0, 결과 XML이 새로 생김, `<test-run>`의 `passed`가 1 이상이고 `failed`가 0. `total`에는 건너뛴 테스트도 들어가므로 `total`이 아니라 `passed`로 본다(2026-11-04 Codex 리뷰 반영). 마지막 줄에 `total`·`passed`·`failed`·`skipped`를 찍고, 실패한 `test-case`의 이름과 메시지를 보여준다. 하나라도 어긋나면 종료 코드 1.
- `tools/unity-selftest.sh`: 가짜 Unity(`UNITY_EDITOR`로 바꿔 끼움)로 판정을 확인한다. 한 개 통과는 성공, 전부 건너뜀·한 개 실패·테스트 없음·결과 파일 없음은 실패여야 한다.
- 결과 XML이 없으면 로그의 `error CS` 줄을 보여준다. 다른 Unity가 프로젝트를 열고 있다는 로그가 있으면 "Unity 에디터를 닫고 다시 실행하세요"를 찍는다.
- `run <메서드>`: 먼저 `TestResults/run.log`를 지우고 `-batchmode -projectPath . -executeMethod <메서드> -quit -logFile TestResults/run.log`로 실행한다. 실패하면 로그의 오류 줄을 보여주고 Unity의 종료 코드를 그대로 돌려준다.

- [x] **Step 3: 패키지를 확인하고 테스트 어셈블리 두 개를 만든다**

`Packages/manifest.json`에 `com.unity.inputsystem`, `com.unity.test-framework`가 있는지 확인한다(설계 5.1). 없으면 manifest를 손으로 고치지 않고 Package Manager 창이나 배치 모드로 실행한 `UnityEditor.PackageManager.Client.Add`로 추가한다. 맞는 버전을 Unity가 고르게 하기 위해서다(Unity 플러그인 `unity-package-management`). 템플릿에 들어 있는 실험 패키지 `com.unity.pipeline`(Unity CLI용)은 쓰지 않기로 했으므로 같은 방법(`Client.Remove`)으로 뺀다.

테스트 어셈블리는 Unity 표준 설정을 쓴다: references `UnityEngine.TestRunner`·`UnityEditor.TestRunner`, precompiled `nunit.framework.dll`, `overrideReferences: true`, `autoReferenced: false`, defineConstraints `UNITY_INCLUDE_TESTS`. EditMode는 `includePlatforms: ["Editor"]`, PlayMode는 빈 목록(모든 플랫폼)이다.

- [x] **Step 4: 실패하는 테스트를 쓴다**

```csharp
// Tests/EditMode/ProjectSetupTests.cs
[Test]
public void GameLayers_AreDefined()
{
    Assert.That(LayerMask.NameToLayer("Ground"), Is.EqualTo(6));
    Assert.That(LayerMask.NameToLayer("Player"), Is.EqualTo(7));
    Assert.That(LayerMask.NameToLayer("Bullet"), Is.EqualTo(8));
}

// Tests/PlayMode/ProjectSetupTests.cs
[Test]
public void FixedTimestep_Is0_02Seconds()
{
    // Unity 6은 시간을 틱 단위로 바꿔 다뤄서 0.02가 0.0199999921로 나온다(2026-11-04 확인). 그 오차만큼은 허용한다
    Assert.That(Time.fixedDeltaTime, Is.EqualTo(0.02f).Within(1e-6f));
}
```

- [x] **Step 5: 테스트를 돌려 실패를 확인한다**

첫 실행은 Unity가 프로젝트를 처음 가져오느라(`Library/` 생성) 몇 분 걸린다.

Run: `tools/unity.sh test EditMode` → Expected: `GameLayers_AreDefined` FAIL(-1이 나옴)
Run: `tools/unity.sh test PlayMode` → Expected: PASS(Unity 기본값이 바뀌지 않았는지 지키는 테스트다)

- [x] **Step 6: 레이어를 추가한다**

`ProjectSettings/TagManager.asset`의 `layers:` 목록에서 인덱스 6·7·8 자리에 `Ground`, `Player`, `Bullet`을 넣는다.

- [x] **Step 7: 테스트를 돌려 통과를 확인한다**

Run: `tools/unity.sh test EditMode && tools/unity.sh test PlayMode` → Expected: 둘 다 `failed=0`

이어서 스크립트가 예전 결과를 읽지 않는지 확인한다. `ProjectSetupTests.cs`(EditMode)에 일부러 컴파일 오류를 한 줄 넣고 `tools/unity.sh test EditMode`를 돌린다 → Expected: 종료 코드 1, `error CS` 줄 표시, 통과로 보고하지 않음. 확인한 뒤 되돌린다.

Run: `tools/unity-selftest.sh` → Expected: 다섯 줄 모두 `ok`, 종료 코드 0. 이 검사는 `TestResults`의 EditMode 결과를 덮어쓰므로, 끝난 뒤 진짜 테스트를 다시 돌린다.

- [x] **Step 8: 마무리하고 커밋한다**

공통 마무리를 따른다. 과제: Unity에서 Window > General > Test Runner를 열어 두 테스트를 직접 돌려 보고, Edit > Project Settings > Tags and Layers에서 레이어 세 개를 찾아본다.

```bash
git add -A
git commit -m "chore: add game layers, test assemblies and batch test script"
```

---

### Task 2: 몸 — 평지·벽·천장·끼임·순간이동

설계 8장의 1(끼임 풀기), 2(가로 이동 중 벽), 3(세로 이동 중 착지와 천장), 5(땅 확인)를 만든다. 경사(2의 경사 부분, 3의 미끄러짐)는 Task 8에서, 4의 땅 붙이기는 Task 5에서 더한다. `stickToGround` 매개변수는 Task 5부터 쓴다.

**Files:**
- Create: `Assets/_Project/Scripts/Game.asmdef`, `Assets/_Project/Scripts/Physics/MoveResult.cs`, `Assets/_Project/Scripts/Physics/KinematicMover.cs`
- Create: `Assets/_Project/Tests/PlayMode/TestWorld.cs`, `Assets/_Project/Tests/PlayMode/KinematicMoverTests.cs`
- Modify: `Assets/_Project/Tests/PlayMode/Game.Tests.PlayMode.asmdef`(references에 `Game`)

**Interfaces:**
- Produces:

```csharp
namespace Game
{
    public struct MoveResult
    {
        public bool IsGrounded;
        public Vector2 GroundNormal;
        public float GroundAngle;              // 도(°)
        public Collider2D GroundCollider;
        public bool HitWallLeft, HitWallRight, HitCeiling;
    }

    [RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
    public class KinematicMover : MonoBehaviour
    {
        public Vector2 Position { get; }       // 상자 가운데. 이번 스텝의 실제 위치
        public float MaxSlopeAngle { get; set; } // PlayerController가 매 스텝 MovementSettings 값으로 맞춘다
        public void Configure(LayerMask groundMask, float maxSlopeAngle);
        public MoveResult Move(Vector2 delta, bool stickToGround);
        public void Teleport(Vector2 position);
    }
}

// Game.Tests.PlayMode
public static class TestWorld
{
    public static GameObject CreateBox(Rect rect);            // Ground 레이어 BoxCollider2D
    public static CompositeCollider2D CreateBlocks(params Rect[] blocks); // Ground 레이어 상자 조각들을 Merge로 합친 지형. 설계 5.5 설정
    public static KinematicMover CreateMover(Vector2 center); // 0.75×1.5 상자, Player 레이어, Ground 마스크, 최대 경사 45°
    public static IEnumerator WaitFixedSteps(int count);      // 물리 스텝을 count번 진행한다
    public static void DestroyAll();                          // [TearDown]에서 부른다
}
```

- [x] **Step 1: 실패하는 테스트를 쓴다**

몸 테스트는 `[UnityTest]`에서 `Move`를 한 번 부를 때마다 `yield return new WaitForFixedUpdate()`로 물리 스텝을 진행한다. `MovePosition`이 다음 물리 계산 때 반영되기 때문이다(설계 8장). 바닥 윗면은 y = 0이고, 상자 가운데가 y = 0.75이면 발이 바닥에 닿는다. 위치는 `KinematicMover.Position`으로 잰다. `transform.position`은 화면 보간 위치라서 물리 스텝보다 늦을 수 있다. 이 규칙은 이후 모든 PlayMode 테스트에 적용한다.

```csharp
[UnityTest] // 설계 몸 테스트 1
public IEnumerator StandingOnFlatGround_DoesNotMoveForOneSecond()
{
    TestWorld.CreateBox(new Rect(-10, -1, 20, 1));
    var mover = TestWorld.CreateMover(new Vector2(0, 0.75f));
    var start = mover.Position;
    for (int i = 0; i < 50; i++)
    {
        Assert.That(mover.Move(Vector2.zero, stickToGround: true).IsGrounded, Is.True);
        yield return new WaitForFixedUpdate();
    }
    Assert.That(Vector2.Distance(mover.Position, start), Is.LessThan(1f / 16f));
}
```

나머지 테스트(위치 오차 0.02):

| 테스트 | 준비 | 확인 |
|---|---|---|
| `MovingRight_StopsAtWallAndReportsHitWallRight` | 바닥 `Rect(-10, -1, 20, 1)`, 벽 `Rect(3, 0, 1, 5)`, 몸 (0, 0.75) | `Move((0.48, 0), true)` 20번 뒤 `HitWallRight`, 상자 오른쪽 끝(`Position.x + 0.375`) = 3 |
| `MovingLeft_StopsAtWallAndReportsHitWallLeft` | 같은 바닥, 벽 `Rect(-4, 0, 1, 5)` | `HitWallLeft`, 상자 왼쪽 끝 = -3 |
| `MovingUp_StopsAtCeilingAndReportsHitCeiling` | 천장 `Rect(-5, 3, 10, 1)`, 몸 (0, 0.75) | `Move((0, 0.5), false)` 반복 뒤 `HitCeiling`, 상자 윗끝 = 3 |
| `FallingFast_DoesNotTunnelThroughThinFloor`(설계 몸 테스트 6의 몸 부분) | 두께 1 바닥 `Rect(-5, -1, 10, 1)`, 몸 (0, 5) | `Move((0, -0.6), false)` 20번 뒤 `IsGrounded`, `Position.y` = 0.75 |
| `StartingInsideWall_IsPushedOut`(설계 몸 테스트 13) | 상자 `Rect(0, 0, 2, 2)`, 몸 (0.2, 1) | `Move(Vector2.zero, false)` 한 번 뒤 skin만큼 작은 상자의 `Physics2D.OverlapBox` 결과가 null |
| `Teleport_MovesWithoutSweeping` | 몸 (0, 0.75)과 목표 사이에 벽 `Rect(4, 0, 1, 5)` | `Teleport((10, 0.75))` 뒤 `Position` = (10, 0.75) |
| `DashingAcrossBlockSeams_NeverHitsWall`(Review Focus 1) | `CreateBlocks`로 1칸짜리 상자 35개를 나란히(x -5~30, y -1~0), 몸 (0, 0.75) | `Move((0.48, 0), true)` 40번 동안 `HitWallRight`가 한 번도 없고 매번 `IsGrounded`, 끝에 `Position.x` = 19.2 |
| `FallingWhilePressingIntoWall_SlidesDown`(Review Focus 4) | 벽 `Rect(1, -10, 1, 20)`, 몸 (0.625, 5) | `Move((0.24, -0.3), false)` 10번 모두 y가 0.3씩 줄고 `HitWallRight` |

- [x] **Step 2: 테스트를 돌려 실패를 확인한다**

Run: `tools/unity.sh test PlayMode` → Expected: 컴파일 실패(`KinematicMover`가 없음)

- [x] **Step 3: `MoveResult`와 `KinematicMover`를 만든다**

설계 8장 순서를 따르되, 경사 처리는 비워 두고 부딪힌 면은 모두 벽(가로)이나 천장·바닥(세로)으로 본다.

- 검사는 skin(`_skinWidth` 0.03. 처음 계획의 0.01은 Unity 2D 물리의 겹침 판정 여유 0.02보다 작아 실행 중에 바꿨다, 설계 8장)만큼 작은 상자로 한다: `Physics2D.BoxCast(Position, size - 2·skin, 0, 방향, 거리 + skin, groundMask)`. 실제 이동 거리는 `max(0, hit.distance - skin)`.
- 걸을 수 있는 면: `Vector2.Angle(normal, Vector2.up) <= MaxSlopeAngle + SlopeAngleTolerance`(`const` 0.01°, Review Focus 2).
- 끼임 풀기: 작은 상자로 `Physics2D.OverlapBox`해서 찾은 충돌체마다 `_collider.Distance(other)`의 `normal × distance`만큼 옮긴다. 최대 `MaxDepenetrationPasses`(`const` 4)번 하고, 그래도 겹치면 `Debug.LogWarning`. `Distance`는 Rigidbody2D의 현재 위치를 기준으로 재므로 매번 `rb.position = Position`으로 맞춘 뒤 잰다. 끼임은 드물어서 이때 화면 보간이 한 번 끊겨도 괜찮다.
- `Awake`: Rigidbody2D를 Kinematic·Interpolate로 맞추고 `Position = rb.position`. groundMask가 비어 있으면 에러 로그를 남기고 `enabled = false`.
- `Move` 끝에 `rb.MovePosition(Position)`. 직전에 땅에 있었는지와 바닥 법선을 다음 `Move`를 위해 기억한다.
- `Teleport`: `Position`, `rb.position`, `transform.position`을 함께 바꾸고 직전 땅 정보를 지운다.
- `TestWorld`: 만든 뒤 `Physics2D.SyncTransforms()`를 부른다. 합친 지형은 `CompositeCollider2D.GenerateGeometry()`로 충돌 모양을 바로 만든다.

- [x] **Step 4: 테스트를 돌려 통과를 확인한다**

Run: `tools/unity.sh test PlayMode` → Expected: `failed=0`

- [x] **Step 5: 마무리하고 커밋한다**

과제: `MovingRight` 테스트의 벽을 x = 3에서 5로 옮기면 확인값을 어떻게 바꿔야 할지 먼저 맞혀 본 뒤, 바꿔서 실행해 확인한다(끝나면 되돌린다).

```bash
git add -A
git commit -m "feat: add kinematic mover for flat ground, walls and ceilings"
```

---

### Task 3: 입력

**Files:**
- Create: `Assets/_Project/Settings/GameControls.inputactions`
- Create: `Assets/_Project/Scripts/Player/PlayerIntent.cs`, `IPlayerIntentSource.cs`, `PlayerInputReader.cs`
- Create: `Assets/_Project/Tests/PlayMode/PlayerInputReaderTests.cs`
- Modify: `Assets/_Project/Scripts/Game.asmdef`(references에 `Unity.InputSystem`)
- Modify: `Assets/_Project/Tests/PlayMode/Game.Tests.PlayMode.asmdef`(references에 `Unity.InputSystem`, `Unity.InputSystem.TestFramework`)
- Modify: `Packages/manifest.json`(`"testables": ["com.unity.inputsystem"]`. Input System의 테스트 도구 `InputTestFixture`를 쓰려면 필요하다. 패키지 설치가 아니라 manifest 설정이라 직접 쓴다)

**Interfaces:**
- Produces:

```csharp
public struct PlayerIntent
{
    public int MoveX;                        // -1, 0, 1
    public bool JumpPressed, JumpHeld, FireHeld, DashHeld, DownPressed;
}

public interface IPlayerIntentSource
{
    PlayerIntent ConsumeIntent();
}

public class PlayerInputReader : MonoBehaviour, IPlayerIntentSource
{
    public void Configure(InputActionAsset controls);
    public PlayerIntent ConsumeIntent();     // 모아 둔 Pressed 값을 넘기고 비운다. Held와 MoveX는 지금 상태
}
```

`GameControls.inputactions`의 액션 맵 이름은 `Player`다(설계 5.3).

| 액션 | 종류 | 바인딩 |
|---|---|---|
| `Move` | Value(Axis) | 1D Axis 합성 4개: 방향키 ←/→, A/D, `<Gamepad>/leftStick/left`·`right`, `<Gamepad>/dpad/left`·`right` |
| `Jump` | Button | `<Keyboard>/z`, `<Keyboard>/j`, `<Gamepad>/buttonSouth` |
| `Fire` | Button | `<Keyboard>/x`, `<Keyboard>/k`, `<Gamepad>/buttonWest` |
| `Dash` | Button | `<Keyboard>/shift`, `<Gamepad>/rightShoulder` |
| `Down` | Button | `<Keyboard>/downArrow`, `<Keyboard>/s`, `<Gamepad>/leftStick/down`, `<Gamepad>/dpad/down` |

- [x] **Step 1: 실패하는 테스트를 쓴다**

테스트 클래스는 `InputTestFixture`를 상속한다. `SetUp`에서 키보드와 게임패드를 추가하고, 비활성 GameObject에 `PlayerInputReader`를 붙여 `Configure(InputActionAsset.FromJson(File.ReadAllText("Assets/_Project/Settings/GameControls.inputactions")))`한 뒤 활성화한다. 실제 바인딩 파일을 읽으므로 바인딩 실수도 잡힌다.

```csharp
[Test]
public void JumpPress_IsReportedOnceUntilConsumed()
{
    Press(keyboard.zKey);
    var first = reader.ConsumeIntent();
    Assert.That(first.JumpPressed, Is.True);
    Assert.That(first.JumpHeld, Is.True);
    var second = reader.ConsumeIntent();
    Assert.That(second.JumpPressed, Is.False);
    Assert.That(second.JumpHeld, Is.True);
}

[Test] // 점프 버퍼 규칙의 입력 쪽: 눌렀다 뗀 기록이 남아야 낮은 점프가 나간다
public void JumpPressedAndReleasedBeforeConsume_IsPressedButNotHeld()
{
    PressAndRelease(keyboard.zKey);
    var intent = reader.ConsumeIntent();
    Assert.That(intent.JumpPressed, Is.True);
    Assert.That(intent.JumpHeld, Is.False);
}
```

| 테스트 | 입력 | 확인 |
|---|---|---|
| `WasdLayout_MapsToSameIntents` | A, D, J, K, S, Shift를 하나씩 | MoveX -1과 1, JumpPressed, FireHeld, DownPressed, DashHeld |
| `Stick_CountsAsPressedFromHalfTilt` | `Set(gamepad.leftStick, ...)`로 (0.3, 0), (0.7, 0), (-0.7, 0), (0, -0.7) | MoveX 0, 1, -1, 그리고 DownPressed |
| `GamepadButtons_MapToJumpFireDash` | buttonSouth, buttonWest, rightShoulder, 십자키 왼쪽 | JumpPressed, FireHeld, DashHeld, MoveX -1 |
| `DownPress_IsReportedOnce` | ↓를 누른 채 두 번 꺼낸다 | 첫 번째만 DownPressed |
| `ArrowLayout_MovesAndFires` | ←, →, X를 하나씩 | MoveX -1과 1, FireHeld |
| `ButtonsPressedWhileDisabled_AreHeldButNotPressedAfterEnable` | 끈 채 Z·X·Shift·↓를 누르고 켠다 | 세 Held는 true, JumpPressed·DownPressed는 false |
| `ButtonsHeldThroughReenable_StayHeldWithoutNewPress` | Z·X·Shift를 누른 채 껐다 켠다 | 세 Held는 true, JumpPressed는 false |
| `MissingControls_LogsErrorAndDisables` | Controls 없이 켠다 | 에러 로그, 꺼짐, 빈 입력 |

스틱 값 0.3·0.7은 기준 0.5에서 일부러 멀리 잡았다. 게임패드 스틱에는 기본 데드존 보정이 붙어서 0.5 근처 값은 보정 뒤 조금 달라진다.

- [x] **Step 2: 테스트를 돌려 실패를 확인한다**

Run: `tools/unity.sh test PlayMode` → Expected: 컴파일 실패(`PlayerInputReader`가 없음)

- [x] **Step 3: 입력 파일과 코드를 만든다**

- `OnEnable`: `Player` 맵에서 액션 다섯 개를 찾고, `Jump`·`Down`의 `performed`에 눌림을 기록하는 함수를 연결한 뒤 맵을 켠다. `_controls`가 비어 있으면 에러 로그를 남기고 `enabled = false`.
- `OnDisable`: 연결을 풀고 맵을 끈다. 모아 둔 눌림도 지운다.
- `ConsumeIntent`: `JumpHeld`·`FireHeld`·`DashHeld`는 연결된 컨트롤의 현재 상태(`InputControl.IsPressed()`)를 직접 읽는다. 버튼 액션은 초기 상태 확인을 하지 않아, 켜기 전부터 누르고 있던 버튼을 모르기 때문이다. `MoveX`는 `Move` 값이 Input System 기본 누름 기준(`InputSystem.settings.defaultButtonPressPoint`, 0.5) 이상이면 1, -0.5 이하면 -1, 그 사이면 0. `Down`은 버튼 액션이라 같은 기준을 저절로 쓴다.

- [x] **Step 4: 테스트를 돌려 통과를 확인한다**

Run: `tools/unity.sh test PlayMode` → Expected: `failed=0`

- [x] **Step 5: 마무리하고 커밋한다**

과제: Unity에서 `GameControls`를 더블클릭해 Input Actions 창을 열고 위 표의 바인딩을 하나씩 찾아본다. 그다음 `Jump`의 Z를 C로 바꿔 어느 테스트가 실패하는지 확인하고 되돌린다.

```bash
git add -A
git commit -m "feat: add player input reader with keyboard and gamepad bindings"
```

---

### Task 4: `PlayerMovement` — 걷기·대시·낙하

설계 7.2 전체와 7.3 중 중력·최대 낙하 속도·착지를 만든다. 점프는 Task 7에서 더한다. 떨어지기를 여기서 먼저 만드는 이유는, 처음 플레이하는 Task 6에서 시작 지점의 캐릭터가 땅에 내려서야 하기 때문이다.

**Files:**
- Create: `Assets/_Project/Scripts/Player/MovementSettings.cs`, `MovementState.cs`, `PlayerMovement.cs`
- Create: `Assets/_Project/Tests/EditMode/FakeBody.cs`, `Assets/_Project/Tests/EditMode/PlayerMovementWalkTests.cs`
- Modify: `Assets/_Project/Tests/EditMode/Game.Tests.EditMode.asmdef`(references에 `Game`)

**Interfaces:**
- Consumes: `MoveResult`(Task 2), `PlayerIntent`(Task 3)
- Produces:

```csharp
[CreateAssetMenu(menuName = "SarshaDash/Movement Settings")]
public class MovementSettings : ScriptableObject
{
    // 설계 7.1의 이름과 시작 값 그대로. Inspector에서 고치는 데이터라 public 필드로 둔다
    public float walkMaxSpeed = 12f, dashMaxSpeed = 24f, timeToWalkMax = 0.3f, timeToStop = 0.25f;
    public float turnMultiplier = 3f, airControl = 0.7f, airDrag = 0.3f;
    public float jumpHeight = 5f, timeToApex = 0.38f, fallGravityMultiplier = 1.6f, maxFallSpeed = 22f;
    public float jumpCutMultiplier = 0.5f, coyoteTime = 0.1f, jumpBufferTime = 0.1f, maxSlopeAngle = 45f;
    public float groundPoundHoverTime = 0.15f, groundPoundFallSpeed = 30f, groundPoundLandTime = 0.1f;

    public float Acceleration => walkMaxSpeed / timeToWalkMax;                // 40
    public float Deceleration => walkMaxSpeed / timeToStop;                   // 48
    public float RiseGravity => 2f * jumpHeight / (timeToApex * timeToApex); // 약 69.25
    public float JumpSpeed => 2f * jumpHeight / timeToApex;                  // 약 26.32
}

public enum MovementState { Grounded, Airborne, GroundPoundHover, GroundPoundFall, GroundPoundLand }

public class PlayerMovement
{
    public PlayerMovement(MovementSettings settings);
    public MovementState State { get; }      // 처음엔 Airborne
    public Vector2 Velocity { get; }
    public int Facing { get; }               // 1 또는 -1. 처음엔 1
    public bool CanShoot { get; }            // Task 11 전까지는 늘 true
    public bool WantsGroundStick { get; }    // CalculateStep이 정한다. Task 4에서는 State == Grounded
    public Vector2 CalculateStep(PlayerIntent intent, float dt);
    public void ApplyMoveResult(MoveResult result);
}

// Game.Tests.EditMode: 바닥 높이만 아는 가짜 몸. Position은 발 위치다
public class FakeBody
{
    public FakeBody(float groundY = 0f, float edgeX = float.PositiveInfinity); // edgeX보다 오른쪽은 바닥이 없다
    public Vector2 Position;
    public MoveResult Move(Vector2 delta);   // 바닥 아래로 내려가면 바닥 위로 맞추고 IsGrounded
    public static MoveResult Step(PlayerMovement movement, FakeBody body, PlayerIntent intent, int steps = 1); // dt 0.02로 steps번
}
```

- [x] **Step 1: 실패하는 테스트를 쓴다**

테스트마다 `ScriptableObject.CreateInstance<MovementSettings>()`(시작 값)를 쓰고, 따로 적지 않았으면 빈 입력으로 한 스텝 진행해 땅 상태로 시작한다. 속도 오차는 0.01이다. 입력 상수는 `Right = new() { MoveX = 1 }`, `RightDash = new() { MoveX = 1, DashHeld = true }`, `Left = new() { MoveX = -1 }`이고 빈 입력은 `default`다.

```csharp
[Test] // 설계 PlayerMovement 테스트 1
public void HoldingRight_ReachesWalkSpeedIn0_3s()
{
    FakeBody.Step(movement, body, Right, steps: 15);
    Assert.That(movement.Velocity.x, Is.EqualTo(12f).Within(0.01f));
}

[Test] // 설계 PlayerMovement 테스트 3(경계 앞뒤 스텝에서 확인)
public void ReleasingDashAt24_SlowsTo12Between0_24And0_26s()
{
    FakeBody.Step(movement, body, RightDash, steps: 30);
    FakeBody.Step(movement, body, Right, steps: 12);
    Assert.That(movement.Velocity.x, Is.GreaterThan(12f));
    FakeBody.Step(movement, body, Right);
    Assert.That(movement.Velocity.x, Is.EqualTo(12f).Within(0.01f));
}
```

| 테스트 | 진행 | 확인 |
|---|---|---|
| `HoldingRightWithDash_ReachesDashSpeedIn0_6s`(테스트 2) | 대시와 오른쪽 30스텝 | vx = 24 |
| `ReleasingInputAt12_StopsBetween0_24And0_26s`(테스트 4) | 12까지 간 뒤 빈 입력 12스텝, 그리고 1스텝 더 | vx > 0, 그다음 vx = 0 |
| `OppositeInput_SlowsThreeTimesFasterThanNoInput`(테스트 5) | 12에서 빈 입력 1스텝과 왼쪽 1스텝을 따로 진행 | 줄어든 양이 정확히 3배 |
| `InAirAboveMaxSpeed_HoldingSameDirection_KeepsSpeed`(테스트 6) | `edgeX` 10인 몸에서 24로 대시해 떨어진 뒤 대시 없이 오른쪽 10스텝 | vx = 24 |
| `FallSpeed_NeverExceeds22`(테스트 11) | `groundY` -1000인 몸에서 빈 입력 100스텝 | 매 스텝 vy ≥ -22, 마지막 vy = -22 |
| `HitWallRight_ZeroesRightwardSpeed`(테스트 15의 벽 부분) | 12에서 `ApplyMoveResult(new MoveResult { IsGrounded = true, GroundNormal = Vector2.up, HitWallRight = true })` | vx = 0 |
| `Facing_FollowsLastHorizontalInput`(설계 7.2) | 처음 → 왼쪽 1스텝 → 빈 입력 1스텝 | 1 → -1 → -1 |
| `NoInputInAir_SlowsByAirDrag`(설계 7.2) | 12로 걸어 떨어진 뒤 빈 입력 1스텝 | vx = 12 - 48 × 0.3 × 0.02 = 11.712 |
| `Landing_SetsGroundedAndStopsFalling` | 바닥 위 3칸에서 빈 입력으로 떨어뜨린다 | 착지한 스텝에 State = Grounded, vy = 0 |
| `HitWallLeft_ZeroesOnlyLeftwardSpeed` | -12에서 `HitWallRight`, 그다음 `HitWallLeft` | vx -12 그대로, 그다음 0 |

- [x] **Step 2: 테스트를 돌려 실패를 확인한다**

Run: `tools/unity.sh test EditMode` → Expected: 컴파일 실패(`PlayerMovement`가 없음)

- [x] **Step 3: `MovementSettings`, `MovementState`, `PlayerMovement`를 만든다**

- 가로: 설계 7.2 그대로(땅과 공중, 대시 최고 속도, 반대 방향, 공중 저항). 벽에 막힌 방향의 vx는 0.
- 세로: 땅에서는 중력이 없고 vy = 0. 공중에서는 vy ≥ 0이면 `RiseGravity`, vy < 0이면 `RiseGravity × fallGravityMultiplier`. vy는 `-maxFallSpeed`보다 작아지지 않는다.
- 이동량: (이전 속도 + 새 속도) ÷ 2 × dt.
- `ApplyMoveResult`: 공중이고 `IsGrounded`이고 vy ≤ 0이면 착지한다(Grounded, vy = 0). 땅이었는데 `IsGrounded`가 아니면 Airborne.
- `Facing`: MoveX가 0이 아니면 그 값으로 바꾼다.

- [x] **Step 4: 테스트를 돌려 통과를 확인한다**

Run: `tools/unity.sh test EditMode` → Expected: `failed=0`

- [x] **Step 5: 마무리하고 커밋한다**

과제: `MovementSettings.cs`에서 `turnMultiplier`의 시작 값을 1로 바꾸면 `OppositeInput` 테스트가 왜 실패하는지 먼저 설명해 보고, 실행해 확인한 뒤 되돌린다.

```bash
git add -A
git commit -m "feat: add movement brain for walking, dashing and falling"
```

---

### Task 5: PlayerController·맵 경계·맵 밖 낙하

설계 6.4의 흐름 중 1~4번과 7번(맵 밖 낙하)을 만든다. 5번(스프링)은 Task 10, 6번(쏘기)은 Task 12에서 더한다.

**Files:**
- Create: `Assets/_Project/Scripts/Player/PlayerController.cs`, `Assets/_Project/Scripts/Level/LevelBounds.cs`
- Create: `Assets/_Project/Tests/PlayMode/FakeIntentSource.cs`, `LevelBoundsTests.cs`, `PlayerControllerTests.cs`
- Modify: `Assets/_Project/Scripts/Player/PlayerMovement.cs`(`ResetToAirborne`), `Assets/_Project/Tests/PlayMode/TestWorld.cs`(`CreateLevelBounds`, `CreatePlayer`), `Assets/_Project/Tests/EditMode/PlayerMovementWalkTests.cs`
- Modify: `Assets/_Project/Scripts/Physics/KinematicMover.cs`(땅 붙이기, Task 8에서 당겨 옴), `Assets/_Project/Tests/PlayMode/KinematicMoverTests.cs`

**Interfaces:**
- Consumes: `KinematicMover`(Task 2), `IPlayerIntentSource`·`PlayerInputReader`(Task 3), `PlayerMovement`·`MovementSettings`(Task 4)
- Produces:

```csharp
public class LevelBounds : MonoBehaviour
{
    public Rect WorldRect { get; }             // Awake에서 Ground의 합쳐진 충돌 모양 크기로 계산한다
    public void Configure(CompositeCollider2D ground);
}

[RequireComponent(typeof(KinematicMover))]
public class PlayerController : MonoBehaviour
{
    public Vector2 Velocity { get; }
    public bool IsGrounded { get; }            // State가 Grounded 또는 GroundPoundLand
    public int Facing { get; }
    public MovementState State { get; }
    public MovementSettings Settings { get; }
    public void Configure(MovementSettings settings, LevelBounds levelBounds, Transform spawnPoint);
    public void SetIntentSource(IPlayerIntentSource source); // 부르지 않으면 같은 GameObject의 PlayerInputReader
}

// PlayerMovement에 추가
public void ResetToAirborne();                 // 속도 0, Airborne, 타이머 비움(설계 7.9)

// Game.Tests.PlayMode
public class FakeIntentSource : IPlayerIntentSource
{
    public PlayerIntent Next;                  // 매번 이 값을 넘긴다. JumpPressed·DownPressed는 한 번 넘기면 지운다
    public PlayerIntent ConsumeIntent();
}
// TestWorld에 추가
public static LevelBounds CreateLevelBounds(CompositeCollider2D ground);
// bounds가 없으면 Default 레이어(몸의 검사 대상이 아님)에 넓은 경계용 지형(-100~100 × -50~50)을 만들어 쓴다.
// spawn이 없으면 center를 쓴다. MovementSettings는 시작 값
public static PlayerController CreatePlayer(Vector2 center, FakeIntentSource input, LevelBounds bounds = null, Vector2? spawn = null);
```

- [x] **Step 1: 실패하는 테스트를 쓴다**

```csharp
[Test]
public void WorldRect_MatchesGroundBlocks()
{
    var ground = TestWorld.CreateBlocks(new Rect(0, 0, 4, 1), new Rect(4, 0, 6, 5)); // 붙어 있는 조각 두 개
    var rect = TestWorld.CreateLevelBounds(ground).WorldRect;
    Assert.That(rect.xMin, Is.EqualTo(0f).Within(0.01f));
    Assert.That(rect.xMax, Is.EqualTo(10f).Within(0.01f));
    Assert.That(rect.yMin, Is.EqualTo(0f).Within(0.01f));
    Assert.That(rect.yMax, Is.EqualTo(5f).Within(0.01f));
}
```

| 테스트 | 준비와 진행 | 확인 |
|---|---|---|
| `HoldingRight_WalksAt12AfterHalfSecond` | 바닥 위 플레이어, `input.Next = new() { MoveX = 1 }`, 25스텝 | vx = 12(0.01), `IsGrounded`, 3칸 넘게 전진 |
| `FallingBelowMap_RespawnsAtSpawnPoint`(설계 몸 테스트 12) | 블록 `Rect(0, 0, 10, 1)`, 시작 지점 (3, 1.8), 플레이어를 맵 오른쪽 바깥 허공 (15, 3)에 두고 100스텝 | 시작 지점 바닥 위 (3, 1.75)에 서 있다(오차 0.02) |
| `MissingSettings_LogsErrorAndDisables`(설계 6.5) | `LogAssert.Expect(LogType.Error, new Regex("MovementSettings"))`, `Configure(null, ...)`로 직접 만든다 | `controller.enabled == false` |
| `ResetToAirborne_StopsAndBecomesAirborne`(EditMode) | 24로 대시하는 중에 `ResetToAirborne()` | State = Airborne, Velocity = (0, 0) |
| `MissingGround_LogsErrorAndDisables`(설계 6.5) | `CreateLevelBounds(null)` | 에러 로그, `enabled == false` |
| `SlightlyAboveGround_StickToGround_SnapsDown`(설계 8장 4) | 바닥에서 0.05 뜬 몸으로 `Move(Vector2.zero, stickToGround: true)` | `IsGrounded`, y = 0.75(0.02) |

- [x] **Step 2: 테스트를 돌려 실패를 확인한다**

Run: `tools/unity.sh test EditMode && tools/unity.sh test PlayMode` → Expected: 컴파일 실패(`PlayerController`·`LevelBounds`가 없음)

- [x] **Step 3: `LevelBounds`, `PlayerController`, `ResetToAirborne`를 만든다**

- `LevelBounds.Awake`: `_ground.bounds`(합쳐진 충돌 모양의 경계 상자)로 `WorldRect`를 만든다. `_ground`가 비어 있으면 에러 로그 + `enabled = false`.
- `PlayerController.Awake`: 연결(settings, levelBounds, spawnPoint, 입력)을 확인한다. 빠진 것이 있으면 그 이름을 넣어 에러 로그를 남기고 `enabled = false`. 다 있으면 `PlayerMovement`를 만든다.
- `FixedUpdate`: `mover.MaxSlopeAngle = settings.maxSlopeAngle` → 설계 6.4의 1~4번 → 7번: 발 높이(`mover.Position.y` - 상자 높이의 절반)가 `WorldRect.yMin - _respawnDepth`(5)보다 낮으면 `mover.Teleport(spawnPoint.position)`과 `movement.ResetToAirborne()`.
- 자식 `Visual`이 있으면 바라보는 방향에 맞춰 y축 회전을 0°(오른쪽)·180°(왼쪽)로 맞춘다(설계 5.6). 없으면 건너뛴다(테스트용 플레이어에는 모델이 없다).
- 땅 붙이기(설계 8장 4, Task 8에서 당겨 옴): `KinematicMover.Move`에서 `stickToGround`이면 아래로 |delta.x| × tan(`MaxSlopeAngle`) + `_groundSnapPadding`(1/16)만큼 검사해, 걸을 수 있는 면 위로 내려간다. 땅 확인(5)은 0.04칸 가까이 떠 있어도 땅으로 쳐서, 이게 없으면 시작 지점에서 천천히 내려앉은 몸이 뜬 채로 선다(`FallingBelowMap`이 찾았다). 이미 바닥에 닿아 있으면 0만큼 내려가므로 "아직 땅이 아니면" 조건은 따로 검사하지 않는다.

- [x] **Step 4: 테스트를 돌려 통과를 확인한다**

Run: `tools/unity.sh test EditMode && tools/unity.sh test PlayMode` → Expected: 둘 다 `failed=0`

- [x] **Step 5: 마무리하고 커밋한다**

과제: `PlayerController.FixedUpdate`를 설계 6.4의 흐름과 한 줄씩 맞춰 보고, 각 줄이 몇 번에 해당하는지 설명한다.

```bash
git add -A
git commit -m "feat: add player controller, level bounds and fall respawn"
```

---

### Task 6: 임시 3D 도형·프리팹·테스트 맵(첫 플레이)

**Files:**
- Create: `Assets/_Project/Editor/Game.Editor.asmdef`(Editor 전용. references `Game`, `Unity.InputSystem`)
- Create: `Assets/_Project/Editor/SlopeShapes.cs`, `PlaceholderArtGenerator.cs`, `PrefabBuilder.cs`, `TestRangeBuilder.cs`
- Create: `Assets/_Project/Tests/EditMode/BlockPrefabTests.cs`, `TestRangeTests.cs`, `Assets/_Project/Tests/PlayMode/TestRangePlayTests.cs`
- Modify: `Assets/_Project/Tests/EditMode/Game.Tests.EditMode.asmdef`(references에 `Game.Editor`)
- 생성물: `Art/Placeholder/*.mat`(단색 재질), `Art/Placeholder/*.asset`(쐐기 메시), `Prefabs/Player.prefab`, `Prefabs/Blocks/*.prefab`, `Settings/DefaultMovementSettings.asset`, `Scenes/TestRange.unity`

**Interfaces:**
- Consumes: Task 2~5의 컴포넌트와 `Configure` 메서드(`LevelBounds.Configure(CompositeCollider2D)` 포함), `GameControls.inputactions`(Task 3)
- Produces:

```csharp
namespace Game.EditorTools
{
    public static class SlopeShapes
    {
        // 쐐기 10종의 단면 꼭짓점(칸 단위, 조각 가운데가 (0, 0)). 메시와 충돌 모양이 이 표 하나를 쓴다
        public static readonly IReadOnlyDictionary<string, Vector2[]> Outlines;
    }

    public static class PlaceholderArtGenerator
    {
        public const string ArtFolder = "Assets/_Project/Art/Placeholder";
        [MenuItem("SarshaDash/Generate Placeholder Art")] public static void GenerateAll(); // 재질 + 쐐기 메시
    }

    public static class PrefabBuilder
    {
        public const string BlockFolder = "Assets/_Project/Prefabs/Blocks";
        [MenuItem("SarshaDash/Build Prefabs")] public static void BuildAll(); // Player, 블록 조각 11종
    }

    public static class TestRangeBuilder
    {
        public const float CameraFieldOfView = 30f;  // 세로 시야각. Task 9에서 비교해 고른 값을 여기에 넣는다
        public const float CameraViewHeight = 22.5f; // 놀이 평면에서 보이는 세로 칸 수(설계 5.2)
        [MenuItem("SarshaDash/Build Test Range")] public static void BuildScene();
        [MenuItem("SarshaDash/Build All")] public static void BuildAll(); // 그림 → 프리팹 → 씬
    }
}
```

단색 재질(URP Lit, 색은 원작과 겹치지 않게 새로 정했다):

| 재질 | 색 | 쓰는 곳 |
|---|---|---|
| `Player` | #3FA7D6 | 캐릭터 몸 |
| `Nose` | #FFFFFF | 바라보는 쪽 표시 |
| `Block` | #6B5B4B | 상자, 45°·완만한 경사 |
| `Steep` | #8B6B5B | 가파른 면(벽으로 치는 경사) |
| `Spring` | #F2C14E | 스프링(Task 10) |
| `Bullet` | #FFF3B0 | 총알(Task 12) |
| `Finish` | #7BC67B | 도착 표시 |

쐐기 단면(`SlopeShapes`, 칸 단위, 조각 가운데가 (0, 0)). `_l`은 x 부호를 뒤집는다.

- `Slope45_R`: (-0.5,-0.5) (0.5,-0.5) (0.5,0.5)
- `GentleLow_R`: (-0.5,-0.5) (0.5,-0.5) (0.5,0)
- `GentleHigh_R`: (-0.5,-0.5) (0.5,-0.5) (0.5,0.5) (-0.5,0)
- `SteepLow_R`: (-0.5,-0.5) (0.5,-0.5) (0.5,0.5) (0,0.5)
- `SteepHigh_R`: (0,-0.5) (0.5,-0.5) (0.5,0.5)

생성기가 하는 일:
- `PlaceholderArtGenerator`: 위 표의 재질을 만들고, 쐐기 10종의 메시를 단면을 z -1~1로 밀어내 만든다. 면마다 꼭짓점을 따로 둬서 모서리가 각지게 보이게 한다. 상자는 Unity 기본 Cube 메시를 쓴다.
- `PrefabBuilder`:
  - `Blocks/Block`: 루트(레이어 Ground)에 BoxCollider2D(1 × 1, Composite Operation Merge). 자식 `Visual`은 Cube(크기 1 × 1 × 2, `Block` 재질). 맵에서는 루트의 Scale을 늘려 큰 직사각형을 만든다.
  - `Blocks/<쐐기 이름>` 10종: 루트(레이어 Ground)에 PolygonCollider2D(`SlopeShapes` 꼭짓점, Merge), MeshFilter(쐐기 메시), MeshRenderer(재질).
  - `Player`: 루트(레이어 Player)에 Rigidbody2D(Kinematic, Interpolate), BoxCollider2D(0.75 × 1.5), KinematicMover(Ground, 45°), PlayerInputReader(`GameControls`), PlayerController(`DefaultMovementSettings`). 자식 `Visual`(크기 1, 방향 전환 때 돌린다) 아래에 `Body`(Cube 0.75 × 1.5 × 0.75, `Player` 재질)와 `Nose`(Cube 0.2 × 0.2 × 0.2, 위치 (0.45, 0.4, 0), `Nose` 재질). 맵 경계와 시작 지점은 씬에서 연결한다.
  - `CreatePrimitive`가 붙이는 3D 충돌체는 모두 지운다.
  - `DefaultMovementSettings.asset`은 없을 때만 만든다. 다시 만들 때 사용자가 다듬은 값을 지우지 않기 위해서다.
- 이미 있는 파일은 덮어쓴다. 몇 번을 실행해도 결과가 같다.

`TestRange` 씬:
- Directional Light: 회전 (50, -30, 0), 부드러운 그림자.
- Main Camera: 원근, 세로 시야각 `CameraFieldOfView`, 배경 단색 #1B1F2B. Player의 자식으로 로컬 위치 (0, 0, -거리)에 둔다(Task 9에서 바꾼다). 거리는 평면에서 세로 `CameraViewHeight`칸이 보이도록 (`CameraViewHeight` ÷ 2) ÷ tan(시야각 ÷ 2)로 계산한다(30°면 41.99). 42를 숫자로 적어 두지 않는 이유는 Task 9에서 시야각을 바꿔도 거리가 따라오게 하기 위해서다.
- `Ground`: 레이어 Ground, Rigidbody2D(Static), CompositeCollider2D(Polygons), LevelBounds(이 CompositeCollider2D 연결). 아래 배치표의 블록 조각을 모두 이 아래에 둔다.
- `SpawnPoint` (3, 0.8, 0), 연결을 마친 Player 인스턴스, 도착 표시(Cube 1 × 2 × 1, `Finish` 재질, 충돌체 없음) (231.5, 1, 0).

테스트 맵 배치(칸 단위. 바닥 윗면 y = 0, 바닥 블록은 y -3~0):

| 구간 | x 범위 | 내용 |
|---|---|---|
| 맵 끝 | x = -1, x = 235 | 벽 기둥 y -3~23 |
| 1 출발 | 0~9 | 평지. 시작 지점 (3, 0.8) |
| 2 긴 평지 | 10~69 | 60칸 직선 |
| 3 점프 | 70~109 | 높이 1 발판 x 72~74, 높이 2 발판 x 77~79, 높이 4 벽 x 83~84, 높이 2 발판 x 89~90과 바로 옆 높이 6 벽 x 91~92, 구덩이 x 97~102(바닥 없음) |
| 4 경사 언덕 | 110~149 | 45° 오르막 x 112~115(0→4), 평지 x 116~119(높이 4), 완만한 내리막 x 120~127(4→0), 평지 x 128~130, 완만한 오르막 x 131~138(0→4), 45° 내리막 x 139~142(4→0), 가파른 면 x 146(0→2)과 기둥 x 147(높이 2) |
| 5 스프링 | 150~174 | 높이 9 선반 x 155~160, 높이 14 선반 x 165~174. 스프링은 Task 10에서 x 153(10칸)과 x 163(15칸)에 놓는다 |
| 6 내려찍기 | 175~189 | 14칸 선반 끝에서 바닥까지 트인 공간 |
| 7 낮은 통로 | 190~204 | 천장 블록 y 3~7(천장 높이 3, 길이 15) |
| 8 사격 벽 | 205~229 | 통로 끝에서 20칸 떨어진 벽 x 225~226(높이 3) |
| 9 도착 | 230~234 | 도착 표시 |

직사각형 구간(바닥 한 구간, 벽, 선반, 천장)은 `Block` 하나를 늘려서 놓고, 경사는 1칸짜리 쐐기를 하나씩 놓는다. 경사 아래는 바닥까지 `Block`으로 채운다. 전체 크기는 가로 237칸 × 세로 26칸이다.

- [x] **Step 1: 실패하는 테스트를 쓴다**

씬 테스트는 `EditorSceneManager.OpenScene(path, OpenSceneMode.Additive)`로 열고 `[TearDown]`에서 닫는다. 비공개 Inspector 필드는 `SerializedObject`로 읽는다. 에디터 모드에서 물리 질의를 하기 전에 `Physics2D.SyncTransforms()`를 부른다. 합친 모양(`GenerateGeometry`)은 다시 만들지 않는다. 게임은 씬에 저장된 모양을 그대로 쓰므로, 저장된 모양을 확인해야 한다(Task 6에서 저장된 모양이 원점 1칸뿐인 문제를 이 테스트가 잡았다).

```csharp
[TestCase("Slope45_R", new[] { -0.5f, -0.5f, 0.5f, -0.5f, 0.5f, 0.5f })]
[TestCase("GentleLow_R", new[] { -0.5f, -0.5f, 0.5f, -0.5f, 0.5f, 0f })]
[TestCase("GentleHigh_R", new[] { -0.5f, -0.5f, 0.5f, -0.5f, 0.5f, 0.5f, -0.5f, 0f })]
[TestCase("SteepLow_R", new[] { -0.5f, -0.5f, 0.5f, -0.5f, 0.5f, 0.5f, 0f, 0.5f })]
[TestCase("SteepHigh_R", new[] { 0f, -0.5f, 0.5f, -0.5f, 0.5f, 0.5f })]
public void SlopePieces_HaveExactColliderShapes(string name, float[] xy)
{
    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabBuilder.BlockFolder}/{name}.prefab");
    var points = prefab.GetComponent<PolygonCollider2D>().points;
    AssertSamePoints(points, xy); // 점 순서와 상관없이 같은 점 집합인지 오차 0.001로 비교
}
```

`_L` 조각 다섯 개는 위 값의 x 부호를 뒤집은 TestCase를 더한다.

| 테스트 | 확인 |
|---|---|
| `SlopePieces_MeshMatchesCollider` | 쐐기 10종 모두, 메시에서 z = -1인 꼭짓점들의 (x, y) 집합이 PolygonCollider2D 꼭짓점 집합과 같다 |
| `Prefabs_HaveNo3DColliders` | `Prefabs/` 아래 모든 프리팹에 3D `Collider`가 하나도 없다 |
| `TestRange_PlayerIsFullyLinked` | PlayerController의 `_settings`·`_levelBounds`·`_spawnPoint`, KinematicMover의 `_groundMask`(Ground), PlayerInputReader의 `_controls`가 모두 채워져 있다 |
| `TestRange_GroundUsesMergedComposite` | `Ground`에 CompositeCollider2D(Polygons)와 Rigidbody2D(Static)가 있고 레이어가 Ground. 그 아래 모든 Collider2D가 레이어 Ground, `compositeOperation == Merge` |
| `TestRange_LayoutMatchesSpecSections` | `Physics2D.OverlapPoint`(Ground 마스크)로 칸 가운데 확인: (83.5, 3.5) 있음·(83.5, 4.5) 없음, (91.5, 5.5) 있음·(91.5, 6.5) 없음, x 97.5~102.5는 모든 높이에서 없음, (190.5, 3.5) 있음·(190.5, 2.5) 없음, (225.5, 2.5) 있음·(225.5, 3.5) 없음 |
| `TestRange_CameraAndLightAreSetUp` | Main Camera가 원근이고 `fieldOfView`가 `TestRangeBuilder.CameraFieldOfView`와 같으며 부모가 Player다. 로컬 z = -(`CameraViewHeight` ÷ 2) ÷ tan(시야각 ÷ 2)(오차 0.1, 30°면 -41.99). 그림자를 켠 Directional Light가 하나 있다 |
| `TestRange_PlayerLandsOnSpawnFloor`(PlayMode) | 씬을 Play 모드로 불러 50스텝 뒤 Player가 켜져 있고 땅 상태이며 (3, 0.75)(오차 0.02)에 서 있다. 씬은 `[UnityTearDown]`에서 내린다 |

- [x] **Step 2: 테스트를 돌려 실패를 확인한다**

Run: `tools/unity.sh test EditMode` → Expected: 컴파일 실패(`PrefabBuilder`가 없음)

- [x] **Step 3: 생성기 네 개를 만든다**

위 표와 설명대로 만든다. 맵은 "직사각형 놓기"와 "쐐기 놓기" 같은 작은 함수로 놓는다.

- 조각을 모두 놓은 뒤 `Physics2D.SyncTransforms()` → `CompositeCollider2D.GenerateGeometry()`를 부르고 저장한다. 조각은 원점에 생긴 뒤 코드로 옮겨지는데, 에디터에서는 옮긴 위치가 물리에 바로 반영되지 않는다. 그래서 이걸 빼면 합친 모양이 원점의 1칸으로 저장되고, Play하면 캐릭터가 바닥을 뚫고 떨어진다(Task 6에서 측정).
- 구간 5의 선반은 벽처럼 바닥부터 채운 직사각형으로 놓는다(배치표에 윗면 높이만 있다).
- 재질과 메시는 이미 있으면 내용만 바꾼다. 새로 만들면 GUID가 바뀌어 프리팹과 씬의 연결이 끊긴다. 다시 실행해도 `.meta`는 그대로고, 씬 파일만 오브젝트 번호가 새로 매겨진다.
- 메뉴에서 실행하면 먼저 묻는다: 열린 씬의 저장하지 않은 변경(`SaveCurrentModifiedScenesIfUserWantsTo`), 그리고 TestRange를 덮어쓸지. 배치 모드에서는 묻지 않는다.

- [x] **Step 4: 생성기를 실행하고 테스트를 돌린다**

Run: `tools/unity.sh run Game.EditorTools.TestRangeBuilder.BuildAll`
Run: `tools/unity.sh test EditMode && tools/unity.sh test PlayMode` → Expected: 둘 다 `failed=0`

- [x] **Step 5: 첫 플레이로 확인한다**

사용자: Unity에서 `Scenes/TestRange`를 열고 Game 창을 1920×1080으로 맞춘 뒤 Play한다. 구간 1·2에서 걷기·대시·방향 전환을 해 보고, 방향을 바꿀 때 코가 돌아가는지, 블록에 그림자가 지는지 본다. 구간 3의 발판은 점프가 아직 없어서 넘지 못한다.

- [x] **Step 6: 마무리하고 커밋한다**

과제 두 가지:
1. `DefaultMovementSettings`에서 `walkMaxSpeed`를 8과 16으로 바꿔 Play하며 느낌을 비교하고 12로 되돌린다(설계 12.4).
2. `Prefabs/Blocks/Block`을 씬에 끌어다 놓고, Scene 창의 Grid Snapping을 켠 채 칸 단위로 옮기고 Scale로 늘려 본다. 확인한 뒤 지운다(Task 13에서 이 방법으로 구간을 만든다).

```bash
git add -A
git commit -m "feat: generate placeholder 3D shapes, prefabs and test range scene"
```

---

### Task 7: 점프

설계 7.3의 나머지(점프 시작, 점프 끊기, 코요테 타임, 점프 버퍼, 천장)를 만든다.

**Files:**
- Modify: `Assets/_Project/Scripts/Player/PlayerMovement.cs`, `Assets/_Project/Tests/PlayMode/PlayerControllerTests.cs`
- Create: `Assets/_Project/Tests/EditMode/PlayerMovementJumpTests.cs`

**Interfaces:**
- Consumes: `FakeBody`(Task 4), `TestWorld.CreatePlayer`·`FakeIntentSource`(Task 5)
- Produces: 공개 형식은 그대로다. `WantsGroundStick`이 "땅 상태이고 이번 스텝에 점프하지 않았음"으로 바뀐다. Task 8부터 몸은 이 값이 true일 때만 경사를 따라가고 땅에 붙는다. 막 뛰어오른 몸을 경사나 땅이 붙잡지 않게 하기 위해서다.

- [x] **Step 1: 실패하는 테스트를 쓴다**

높이는 `body.Position.y`의 최댓값으로 잰다.

```csharp
[Test] // 설계 PlayerMovement 테스트 7
public void HoldingJump_PeaksAtFiveTiles()
{
    var peak = 0f;
    FakeBody.Step(movement, body, new PlayerIntent { JumpPressed = true, JumpHeld = true });
    for (int i = 0; i < 60; i++)
    {
        FakeBody.Step(movement, body, new PlayerIntent { JumpHeld = true });
        peak = Mathf.Max(peak, body.Position.y);
    }
    Assert.That(peak, Is.EqualTo(5f).Within(0.05f));
}
```

| 테스트 | 진행 | 확인 |
|---|---|---|
| `HoldingJumpForOneStep_PeaksBelowTwoTiles`(테스트 8) | 첫 스텝만 누르고 뗀다 | 최고 높이 < 2 |
| `CoyoteTime_AllowsJump0_08sAfterWalkingOff`(테스트 9) | `edgeX`에서 걸어 떨어진 스텝 뒤 4스텝째에 점프 | vy > 20(점프 시작 속도 근처) |
| `CoyoteTime_RejectsJump0_12sAfterWalkingOff`(테스트 9) | 같은 준비로 6스텝째에 점프 | vy < 0 그대로 |
| `JumpBuffer_JumpsOnLandingIfPressed0_08sBefore`(테스트 10) | 떨어지다가 착지 4스텝 전에 누르고 계속 누른다 | 착지한 스텝의 `ApplyMoveResult` 직후 vy > 20 |
| `JumpBuffer_IgnoresPress0_12sBefore`(테스트 10) | 착지 6스텝 전에 누른다 | 착지 뒤 State = Grounded, vy = 0 |
| `BufferedJumpReleasedBeforeLanding_IsLowJump`(설계 7.3) | 착지 4스텝 전에 눌렀다가 바로 뗀다 | 그 점프의 최고 높이 < 2 |
| `BufferedJumpReleasedBeforeLanding_StaysLowIfPressedRightAfter`(설계 7.3, Codex 리뷰) | 위와 같이 뗀 뒤, 착지 바로 다음 스텝에 다시 눌러 계속 누른다 | 최고 높이 < 2 |
| `HitCeiling_ZeroesUpwardSpeed`(테스트 15의 천장 부분) | 점프 직후 `ApplyMoveResult(new MoveResult { HitCeiling = true })` | vy = 0 |
| `JumpStep_DoesNotWantGroundStick` | 땅에서 점프하는 스텝 | `WantsGroundStick == false` |
| `JumpingOffGround_DoesNotStartCoyoteTime`(설계 7.3) | 점프한 뒤 공중에서 0.04초 안에 다시 누른다 | 두 번째 점프가 없다(vy가 계속 줄어든다) |
| `HittingCeiling_StartsFallingImmediately`(PlayMode, 설계 몸 테스트 9) | 바닥과 높이 3 천장 사이에서 점프 | 상자 윗끝이 3 - 0.02 이상이 된 다음 스텝에 `Velocity.y ≤ 0`. 윗끝은 3을 넘지 않는다 |

`JumpBuffer` 테스트는 먼저 같은 높이에서 한 번 떨어뜨려 착지까지의 스텝 수를 센 뒤, 그 수로 누를 스텝을 정한다.

- [x] **Step 2: 테스트를 돌려 실패를 확인한다**

Run: `tools/unity.sh test EditMode && tools/unity.sh test PlayMode` → Expected: 점프 테스트들 FAIL(점프가 아직 없음)

- [x] **Step 3: 점프를 만든다**

- 타이머(버퍼·코요테)는 `CalculateStep` 처음에 dt씩 줄인다. 그 뒤 `JumpPressed`면 `_jumpBufferTimer = jumpBufferTime`.
- 코요테: Grounded에서 `ApplyMoveResult`로 Airborne이 될 때만 `_coyoteTimer = coyoteTime`. 점프나 스프링으로 떠날 때는 0이다.
- 점프 시작은 함수 하나로 둔다: vy = `JumpSpeed`, Airborne, 두 타이머 0, 이번 스텝 점프 표시, 점프 끊기 준비.
- `CalculateStep`: (Grounded이거나 `_coyoteTimer > 0`)이고 `_jumpBufferTimer > 0`이면 점프를 시작한다.
- `ApplyMoveResult`: 공중에서 착지할 때 `_jumpBufferTimer > 0`이면 그 자리에서 점프를 시작한다. 설계 PlayerMovement 테스트 10의 "착지한 스텝에 실행"을 지키기 위해서다. 다음 스텝까지 미루면 누른 지 0.1초가 되어 버퍼 경계에 걸린다.
- 점프 끊기: 점프로 올라가는 중(vy > 0)에 `JumpHeld`가 아니면 vy에 `jumpCutMultiplier`를 한 번만 곱한다. 착지 스텝의 버퍼 점프는 입력을 받지 않는 `ApplyMoveResult`에서 시작하므로, 그 스텝 입력의 `JumpHeld`를 기억해 두었다가 이미 뗐으면 시작하자마자 끊는다(Codex 리뷰).
- 천장: `HitCeiling`이고 vy > 0이면 vy = 0.

- [x] **Step 4: 테스트를 돌려 통과를 확인한다**

Run: `tools/unity.sh test EditMode && tools/unity.sh test PlayMode` → Expected: 둘 다 `failed=0`

- [x] **Step 5: 플레이로 확인한다**

사용자: 구간 3에서 발판, 높이 4 벽(바로 넘음), 높이 6 벽(앞 발판을 밟고 넘음), 구덩이(떨어지면 시작 지점으로)를 확인한다. 구간 7의 낮은 통로는 스프링이 아직 없어 갈 수 없다. 그래서 Play 전에 `SpawnPoint`의 x를 185로 바꿔 둔다. 시작 지점은 맵 밖으로 떨어졌을 때만 쓰므로, 구덩이에 떨어지면 x 185에서 다시 시작한다. 거기서 오른쪽으로 5칸 가면 바닥 위 3~7칸에 떠 있는 천장 블록(x 190~205)이 있다. 그 아래 높이 3칸 터널에 들어가 점프해 천장에 머리를 부딪쳐 보고, 끝나면 x를 3으로 되돌린다.

- [x] **Step 6: 마무리하고 커밋한다**

과제 두 가지(1은 Unity, 2는 VS Code에서 게임 화면 보기):
1. `DefaultMovementSettings`의 `jumpHeight`를 6.5로 바꾸면 높이 6 벽을 바로 넘을 수 있는지 Play로 확인하고 5로 되돌린다.
2. 점프 꼭대기 사진을 찍어 VS Code에서 비교한다. VS Code 터미널에서 `unity status`로 연결을 확인하고 `unity command start`로 Play를 시작한 뒤, Unity의 Game 창을 한 번 눌러 키 입력이 게임으로 가게 한다. 높이 2 발판(x 89~90) 바로 왼쪽 바닥에서 점프 키(Z)를 끝까지 누른 채 제자리 점프하고, 가장 높이 올라갔을 때 ⌘⇧P(일시정지)를 누른다. VS Code로 돌아와 `unity command game_view --output-path Recordings/task7-jump5.png`로 찍는다. `jumpHeight`를 6.5로 바꾸고 ⌘⇧P로 다시 움직여 같은 방법으로 `Recordings/task7-jump6.5.png`를 찍는다. 두 PNG를 나란히 열어 발이 높이 6 벽 꼭대기보다 낮은지 높은지 비교하고, `unity command stop`으로 Play를 끝낸 뒤 `jumpHeight`를 5로 되돌린다.

```bash
git add -A
git commit -m "feat: add jumping with jump cut, coyote time and jump buffer"
```

---

### Task 8: 경사로

설계 7.4와 8장의 경사 부분(2의 경사 따라가기, 3의 미끄러짐)을 더한다. 4의 땅 붙이기는 Task 5에서 먼저 만들었고, 여기서는 내리막에서 그대로 쓴다.

**Files:**
- Modify: `Assets/_Project/Scripts/Physics/KinematicMover.cs`, `Assets/_Project/Tests/PlayMode/TestWorld.cs`(`CreateTerrain`)
- Create: `Assets/_Project/Tests/PlayMode/SlopeTests.cs`

**Interfaces:**
- Consumes: `TestWorld.CreatePlayer`·`FakeIntentSource`(Task 5)
- Produces:

```csharp
// TestWorld에 추가: 왼쪽에서 오른쪽으로 이어지는 표면 꺾은선 아래를 채운 PolygonCollider2D 하나(Ground 레이어). 이음새가 없다
public static GameObject CreateTerrain(params Vector2[] surface);
```

- [x] **Step 1: 실패하는 테스트를 쓴다**

```csharp
[UnityTest] // 설계 몸 테스트 3
public IEnumerator WalkingUpFortyFiveDegreeSlope_KeepsHorizontalSpeed12()
{
    TestWorld.CreateTerrain(new(-20, 0), new(0, 0), new(10, 10), new(30, 10));
    var input = new FakeIntentSource { Next = new() { MoveX = 1 } };
    var player = TestWorld.CreatePlayer(new Vector2(-6, 0.75f), input);
    var mover = player.GetComponent<KinematicMover>();
    yield return TestWorld.WaitFixedSteps(40);   // 평지에서 12까지 가속하고 경사에 올라선다
    var startX = mover.Position.x;
    yield return TestWorld.WaitFixedSteps(10);   // 0.2초
    Assert.That((mover.Position.x - startX) / 0.2f, Is.EqualTo(12f).Within(0.1f));
    Assert.That(player.IsGrounded, Is.True);
}
```

| 테스트 | 지형과 진행 | 확인 |
|---|---|---|
| `StandingOnFortyFiveDegreeSlope_DoesNotSlideForTwoSeconds`(테스트 2) | 45° 경사 가운데에 떨어뜨려 내려놓고 빈 입력 100스텝 | 착지 위치에서 1/16칸 미만으로 움직인다 |
| `DashingDownFortyFiveDegreeSlope_StaysGrounded`(테스트 4) | (-20,10)(0,10)(10,0)(30,0). (-10, 10.75)에서 대시로 출발 | 꼭대기를 넘어 내리막 끝까지 매 스텝 `IsGrounded` |
| `SteepFace_CannotBeWalkedUp`(테스트 5) | (-20,0)(0,0)(1,2)(10,2). 63.4° 면 | 대시로 밀어도 상자 오른쪽 끝이 0 + 0.02를 넘지 않고 계속 땅에 서 있다 |
| `ExactFortyFiveDegreeSlope_IsWalkable`(Review Focus 2) | (-10,0)(0,0)(4,4)(10,4) | 오르막을 끝까지 올라 높이 4 위에 선다(y = 4.75, Grounded) |
| `LandingOnSteepFace_SlidesDown`(설계 7.4) | 63.4° 면 위로 떨어뜨린다 | 면 위에서는 한 번도 Grounded가 아니고, 면 아래 바닥에 내려서서 Grounded |
| `WalkingOffCliff_BecomesAirborne`(설계 7.4) | (-20,2)(0,2)(0,0)(20,0). 높이 2 낭떠러지로 걸어 나간다 | 상자 왼쪽 끝이 0을 지난 첫 스텝에 땅에 붙지 않고 Airborne |
| `JumpStepOnSlope_RisesSameAsOnFlatGround`(설계 몸 테스트 14) | 45° 오르막과 45° 내리막에서 각각 대시하다 점프한다(TestCase 2개) | 점프한 스텝의 세로 이동량 = `JumpSpeed` × 0.02 - ½ × `RiseGravity` × 0.02²(약 0.51, 오차 0.01). 오르막은 경사가 계속 높아져 꼭대기 전에 다시 닿으므로 첫 스텝만 잰다 |
| `JumpingWhileDashingDownhill_PeaksFiveTilesAboveTakeoff`(설계 몸 테스트 14) | 45° 내리막에서 대시하다 점프한다 | 최고 높이 - 뛴 위치 높이 = 5(오차 0.05) |
| `ShortHopWhileDashingUphill_RidesSlopeKeepingSpeed`(몸 테스트 14의 한계, GPT 리뷰) | 45° 오르막을 대시하다 점프를 누르자마자 뗀다 | 그 스텝의 가로 이동 0.48(속도 유지)과 세로 이동 0.48(경사를 따라 오름), 오차 0.01 |

- [x] **Step 2: 테스트를 돌려 실패를 확인한다**

Run: `tools/unity.sh test PlayMode` → Expected: 경사 테스트들 FAIL(아직 경사를 벽으로 본다)

- [x] **Step 3: 경사 처리를 더한다**

- 가로(설계 8장 2): `stickToGround`이고 직전에 땅에 있었고 바닥이 기울어 있으면, 바닥 법선 n에 수직인 진행 방향 (n.y, -n.x) × 부호(delta.x)로 |delta.x| ÷ cos(경사각)만큼 검사하고 이동한다. `stickToGround`가 아니면(점프하는 스텝 포함) 그냥 가로로 움직인다. 부딪힌 면이 걸을 수 있는 면이면 남은 가로 거리를 새 면을 따라 다시 이동한다(`MaxSlopeMoves` `const` 3번).
- 순서(설계 8장): 올라가는 이동(delta.y > 0)은 세로를 가로보다 먼저 한다. 오르막에서 뛸 때 가로 이동이 붙어 있던 경사면에 바로 부딪혀 경사를 따라 올라가 버리지 않게 하기 위해서다. 시작 값으로 45° 오르막을 대시하다 끝까지 누른 점프를 하면, 첫 스텝 뒤 경사면까지 여유가 0.04칸뿐이다. 아주 짧게 눌렀다 뗀 점프는 지금도 첫 스텝 상승량(0.25칸)이 대시 한 스텝 거리(0.48칸)보다 작다. 그래서 경사에 닿고 경사를 따라 올라가며(첫 스텝 0.48칸, 평지는 0.25칸. GPT 리뷰로 찾음), 경사를 벗어나지 못해 안 뛴 것처럼 보인다. 평지와 같게 하려면 부딪힐 때 가로 이동을 줄여야 하는데, 그러면 대시 속도를 잃는다. 1단계는 속도를 지키는 쪽을 택해 `ShortHopWhileDashingUphill_RidesSlopeKeepingSpeed`로 정해 둔다. Task 13에서 점프를 약하게 다듬으면 끝까지 누른 점프도 같아질 수 있으니, 그때 사용자와 다시 정한다.
- 세로(설계 8장 3): 내려가다 가파른 면에 닿으면 남은 이동량에서 법선 성분을 빼서(면에 투영) 그 방향으로 한 번 더 검사하고 이동한다.
- 땅 붙이기(설계 8장 4)는 Task 5에서 만들었다(`StickToGround`). 내리막 테스트가 이것만으로 통과하는지, 경사를 따라가는 가로 이동과 함께 써도 덜컹거리지 않는지 확인한다.

- [x] **Step 4: 테스트를 돌려 통과를 확인한다**

Run: `tools/unity.sh test PlayMode` → Expected: `failed=0`(Task 2의 몸 테스트도 그대로 통과)

- [x] **Step 5: 플레이로 확인한다**

사용자: 구간 4(x 110~149)의 오르막과 내리막을 걷기와 대시로 지나며 덜컹거리지 않는지, 가파른 면(x 146)에서 막히는지 본다. 구간 3은 점프로 지나가도 된다. 아니면 Play 전에 `SpawnPoint`의 x를 106으로 바꿔 두고, 구간 3의 구덩이에 떨어져 구간 4 바로 앞에서 다시 시작한다. 이 경우 끝나면 x를 3으로 되돌린다. 네모 상자가 경사에서 모서리로 서는 것은 의도한 동작이다(설계 13장).

- [x] **Step 6: 마무리하고 커밋한다**

과제 두 가지(1은 Unity, 2는 VS Code에서 게임 화면 보기):
1. `DefaultMovementSettings`의 `maxSlopeAngle`을 30으로 바꾸면 45° 오르막이 어떻게 되는지 Play로 본다. 30인 채로 45° 경사 위에 뛰어 내려앉으면 어떻게 되는지도 본다. 끝나면 45로 되돌린다.
2. 경사에 선 모습을 찍어 비교한다. `unity command start`로 Play를 시작하고, 45° 오르막(x 112~116) 중간에 멈춰 서서 `unity command game_view --output-path Recordings/task8-slope45.png`로 찍는다. `maxSlopeAngle`이 30일 때 오르막 앞에서 막힌 모습은 `Recordings/task8-max30.png`로 찍는다. 두 사진을 나란히 열어 상자가 경사에 모서리로 선 모습과 막힌 모습을 비교한 뒤, `unity command stop`으로 Play를 끝낸다.

```bash
git add -A
git commit -m "feat: add slope walking, ground snapping and steep slides"
```

---

### Task 9: 카메라

설계 7.8을 만들고, 세로 시야각을 비교해 정한다.

**Files:**
- Create: `Assets/_Project/Scripts/Camera/CameraMath.cs`, `Assets/_Project/Scripts/Camera/CameraFollow.cs`, `Assets/_Project/Tests/EditMode/CameraMathTests.cs`
- Modify: `Assets/_Project/Editor/TestRangeBuilder.cs`(카메라를 플레이어 자식에서 빼고 CameraFollow를 연결), `Assets/_Project/Tests/EditMode/TestRangeTests.cs`

**Interfaces:**
- Consumes: `PlayerController.Velocity`·`IsGrounded`·`Settings`(Task 5), `LevelBounds.WorldRect`(Task 5)
- Produces:

```csharp
public static class CameraMath
{
    public static float CalculateLookahead(float velocityX, float dashMaxSpeed, float maxDistance);     // 부호(v) × max × min(|v| ÷ dash, 1)
    public static float CalculateAirBaseline(float baseline, float playerY, float above, float below); // 여유 범위를 벗어난 만큼만 따라간다
    public static Vector2 ClampToBounds(Vector2 center, Rect bounds, Vector2 halfExtents);             // 맵이 화면보다 작은 방향은 맵 가운데
    public static Vector2 CalculateViewHalfExtents(float viewHeight, float aspect);                    // 평면에서 보이는 크기의 절반: (viewHeight ÷ 2 × aspect, viewHeight ÷ 2)
    public static float CalculateDistanceForViewHeight(float viewHeight, float verticalFovDegrees);    // (viewHeight ÷ 2) ÷ tan(시야각 ÷ 2)
}

public class CameraFollow : MonoBehaviour
{
    public void Configure(PlayerController target, LevelBounds levelBounds);
    // [SerializeField] 시작 값(설계 7.8): _maxLookahead 6, _lookaheadTime 0.4, _followTimeX 0.15, _followTimeY 0.2,
    // _airAbove 3, _airBelow 1, _viewHeight 22.5(TestRangeBuilder.CameraViewHeight와 같은 값).
    // 시야각은 Camera.fieldOfView(빌더가 CameraFieldOfView로 넣는다)를 그대로 쓴다
}
```

- [x] **Step 1: 실패하는 테스트를 쓴다**

```csharp
[Test]
public void Lookahead_IsThreeWhenWalkingAndSixWhenDashing()
{
    Assert.That(CameraMath.CalculateLookahead(12f, 24f, 6f), Is.EqualTo(3f).Within(0.001f));
    Assert.That(CameraMath.CalculateLookahead(24f, 24f, 6f), Is.EqualTo(6f).Within(0.001f));
    Assert.That(CameraMath.CalculateLookahead(-12f, 24f, 6f), Is.EqualTo(-3f).Within(0.001f));
    Assert.That(CameraMath.CalculateLookahead(30f, 24f, 6f), Is.EqualTo(6f).Within(0.001f));
}
```

| 테스트 | 입력 | 확인 |
|---|---|---|
| `AirBaseline_MovesOnlyOutsideDeadZone` | 기준 0, 위 3·아래 1에서 플레이어 y 2.5 / 4 / -1.5 | 0 / 1 / -0.5 |
| `Clamp_KeepsViewInsideBounds` | 경계 (0, 0, 100, 30), 반 크기 (20, 11.25), 중심 (5, 5)와 (95, 25) | (20, 11.25)와 (80, 18.75) |
| `Clamp_CentersWhenMapSmallerThanView` | 경계 (0, 0, 30, 10), 중심 (5, 5) | (15, 5) |
| `ViewHalfExtents_FollowAspectRatio`(Review Focus 3) | (22.5, 16/9)와 (22.5, 1.6) | (20, 11.25)와 (18, 11.25) |
| `DistanceForViewHeight_MatchesFov` | (22.5, 30°) | 41.99(오차 0.01) |
| `TestRange_CameraFollowsPlayer`(TestRangeTests) | 씬의 Main Camera | 부모가 없고 CameraFollow의 `_target`·`_levelBounds`가 채워져 있다 |
| `TestRange_RespawnKeepsPlayerOnScreen`(PlayMode, Codex 리뷰) | 구덩이(x 100)에 떨어져 시작 지점으로 돌아온다 | 부활 다음 프레임에 캐릭터가 화면 안에 있다 |

- [x] **Step 2: 테스트를 돌려 실패를 확인한다**

Run: `tools/unity.sh test EditMode` → Expected: 컴파일 실패(`CameraMath`가 없음)

- [x] **Step 3: `CameraMath`와 `CameraFollow`를 만들고 씬 생성기를 고친다**

- `CameraFollow.LateUpdate`: 목표의 화면 위치(보간된 `transform.position`)를 쓴다. 앞보기는 `Mathf.SmoothDamp`로 0.4초에 걸쳐 바꾸고, x는 0.15초, y는 0.2초로 따라간다. 땅에서는 기준 높이 = 플레이어 y, 공중에서는 `CalculateAirBaseline`.
- 평면에서 보이는 반 크기는 `CalculateViewHalfExtents(_viewHeight, camera.aspect)`로 구해 경계에 맞춘다. 카메라 z는 매 프레임 `-CalculateDistanceForViewHeight(_viewHeight, camera.fieldOfView)`로 맞춘다. 시야각을 바꿔도 보이는 세로 칸 수가 그대로가 되게 하기 위해서다.
- 부활하면 카메라도 따라가지 않고 바로 옮겨 온다. `PlayerController`의 `Respawned` 이벤트를 받아 앞보기와 따라가기 속도를 비운다(Codex 리뷰).
- 연결이 비어 있으면 에러 로그 + `enabled = false`.
- `TestRangeBuilder`: 카메라를 씬 최상위로 옮기고 CameraFollow를 붙여 연결한다. 카메라 거리 계산은 `CameraMath.CalculateDistanceForViewHeight(CameraViewHeight, CameraFieldOfView)`로 바꾼다. Task 6의 `TestRange_CameraAndLightAreSetUp`은 "부모가 Player"를 "부모 없음"으로 바꾸고, 기대 거리도 같은 함수로 구한다.

- [x] **Step 4: 생성기를 실행하고 테스트를 돌린다**

Run: `tools/unity.sh run Game.EditorTools.TestRangeBuilder.BuildAll`
Run: `tools/unity.sh test EditMode && tools/unity.sh test PlayMode` → Expected: 둘 다 `failed=0`

- [x] **Step 5: 시야각을 비교해 정한다(설계 7.8)**

사용자와 함께 Game 창 1920×1080에서 Main Camera의 Field of View를 25°, 30°, 40°로 바꿔 가며 구간 2~4를 걷기·대시·점프로 지나 본다. 작을수록 평평하고 클수록 깊이감이 크다. 보이는 세로 칸 수는 22.5로 그대로다. 고른 값은 `TestRangeBuilder.CameraFieldOfView`에 넣고, 이유를 그 줄 주석과 이 Step 아래에 적은 뒤 씬을 다시 만든다. 씬과 테스트가 이 값 하나를 함께 쓰므로 어떤 값을 골라도 테스트는 그대로 통과한다.

결정(2026-11-06): 사용자가 25°·30°·40°를 비교해 시작 값과 같은 30°로 정했다. 값이 그대로라 씬은 다시 만들지 않았다.

미세한 떨림이 보이면 캐릭터의 Interpolate와 LateUpdate 카메라부터 확인한다. 그래도 남으면 고정 시간 간격 1/60초가 방법이지만, 모든 테스트의 스텝 계산이 바뀌므로 바로 바꾸지 않고 사용자와 따로 정한다.

- [x] **Step 6: 플레이로 확인한다**

사용자: 설계 11.2의 카메라 항목(앞을 충분히 보여주는지, 작은 점프에 출렁이지 않는지, 1080p에서 떨리지 않는지)을 본다. Game 창을 16:10(예: 2560×1600)으로 바꿔 놀이 평면 기준으로 맵 밖이 보이지 않는지도 확인한다(Review Focus 3).

- [x] **Step 7: 마무리하고 커밋한다**

과제 두 가지(1은 Unity, 2는 VS Code에서 게임 화면 보기):
1. Main Camera의 `_maxLookahead`를 6에서 3으로 바꿔 대시할 때의 느낌을 비교한다. Play 중에 바꾼 씬 오브젝트 값은 Play를 끄면 저절로 돌아간다.
2. Step 5의 시야각 비교를 사진으로 남긴다. Game 창을 1920×1080으로 두고 구간 3의 높이 4 벽(x 83) 앞에 선다. Main Camera의 Field of View를 25·30·40으로 바꿀 때마다 `unity command game_view --output-path Recordings/task9-fov<값>.png`로 찍는다. 세 장을 나란히 열어 블록 옆면이 보이는 정도(깊이감)를 비교한다. 거리는 CameraFollow가 시야각에 맞춰 매 프레임 다시 구하므로, 세 장 모두 세로 22.5칸이 보여야 한다.

```bash
git add -A
git commit -m "feat: add camera follow with lookahead, air dead zone and bounds"
```

---

### Task 10: 스프링

설계 7.5와 6.4의 5번을 만든다.

**Files:**
- Create: `Assets/_Project/Scripts/Objects/Spring.cs`, `Assets/_Project/Tests/EditMode/PlayerMovementSpringTests.cs`, `Assets/_Project/Tests/PlayMode/SpringTests.cs`
- Modify: `PlayerMovement.cs`(`LaunchBySpring`), `PlayerController.cs`(6.4의 5번), `TestWorld.cs`(`CreateSpring`), `PrefabBuilder.cs`(`Spring.prefab`), `TestRangeBuilder.cs`(스프링 두 개), `TestRangeTests.cs`

**Interfaces:**
- Consumes: `MoveResult.GroundCollider`(Task 2)
- Produces:

```csharp
public class Spring : MonoBehaviour
{
    public float LaunchHeight { get; }   // [SerializeField] _launchHeight 10
    public void Configure(float launchHeight);
}

// PlayerMovement에 추가: 어떤 상태에서든 세로 속도 = √(2 × RiseGravity × height), Airborne.
// 가로 속도 유지, 점프 끊기 없음, 코요테 타임 없음, 내려찍기 상태 해제
public void LaunchBySpring(float height);

// TestWorld에 추가: 1 × 0.5 BoxCollider2D, Ground 레이어
public static Spring CreateSpring(Vector2 center, float launchHeight);
```

- [x] **Step 1: 실패하는 테스트를 쓴다**

```csharp
[Test] // 설계 PlayerMovement 테스트 14
public void SpringLaunch_PeaksAtLaunchHeightEvenIfJumpReleased()
{
    movement.LaunchBySpring(10f);
    var start = body.Position.y;
    var peak = start;
    for (int i = 0; i < 80; i++)
    {
        FakeBody.Step(movement, body, default); // 점프 버튼을 누르지 않는다
        peak = Mathf.Max(peak, body.Position.y);
    }
    Assert.That(peak - start, Is.EqualTo(10f).Within(0.05f));
}
```

| 테스트 | 진행 | 확인 |
|---|---|---|
| `SpringLaunch_KeepsHorizontalSpeed` | 12로 걷다가 `LaunchBySpring(10)` | vx = 12 |
| `SpringLaunch_DoesNotStartCoyoteTime`(설계 7.3) | 발사하고 2스텝 뒤에 점프를 누른다 | 3스텝 뒤 vy = 발사 속도 - 69.25 × 0.06(오차 0.01). 점프 시작 속도 26.32로 바뀌지 않는다 |
| `FallingOntoSpring_LaunchesToTenTilesAboveSpringTop`(PlayMode, 설계 몸 테스트 7) | 바닥 위 스프링(윗면 0.5) 위로 떨어뜨린다 | 발 최고 높이 - 0.5 = 10(오차 0.1) |
| `RunningIntoSpringSide_IsBlockedWithoutLaunch`(PlayMode, 설계 몸 테스트 8) | 바닥 위 스프링 옆면으로 걸어간다 | 상자 오른쪽 끝이 스프링 왼쪽 면에서 멈추고 vy는 0 그대로 |
| `WalkingOntoLevelSpring_Launches`(PlayMode, 설계 7.5) | 윗면이 옆 바닥과 같은 높이인 스프링 위로 걸어간다 | 스프링을 다 지나기 전에 vy > 30 |
| `TestRange_HasTwoSprings`(TestRangeTests) | 씬 | x 153.5에 높이 10, x 163.5에 높이 15 스프링이 Ground 레이어로 있고, 둘 다 `Ground`의 자식이 아니다 |

- [x] **Step 2: 테스트를 돌려 실패를 확인한다**

Run: `tools/unity.sh test EditMode && tools/unity.sh test PlayMode` → Expected: 컴파일 실패(`Spring`이 없음)

- [x] **Step 3: 스프링을 만든다**

- `PlayerController.FixedUpdate`의 4번 뒤: `result.IsGrounded`이고 `result.GroundCollider`에 `Spring`이 있으면 `movement.LaunchBySpring(spring.LaunchHeight)`(설계 6.4의 5번).
- `Spring.prefab`: 루트(레이어 Ground)에 BoxCollider2D(1 × 0.5, Composite Operation None)와 Spring. 자식 `Visual`은 Cube(1 × 0.5 × 1, `Spring` 재질, 3D 충돌체 없음). 씬에서 `Ground` 아래에 넣지 않는다(설계 5.5: 합치면 어느 충돌체가 스프링인지 알 수 없다).
- `TestRangeBuilder`: 스프링 A (153.5, 0.25) 높이 10, 스프링 B (163.5, 0.25) 높이 15.

- [x] **Step 4: 생성기를 실행하고 테스트를 돌린다**

Run: `tools/unity.sh run Game.EditorTools.TestRangeBuilder.BuildAll`
Run: `tools/unity.sh test EditMode && tools/unity.sh test PlayMode` → Expected: 둘 다 `failed=0`

- [x] **Step 5: 플레이로 확인한다**

사용자: 구간 5에서 스프링 A(x 153)로 9칸 선반, 스프링 B(x 163)로 14칸 선반에 올라 본다. 스프링은 높이 반 칸이라 점프해서 올라탄다. 점프 버튼을 떼도 높이가 같은지, 스프링 옆면에 막히는지 본다. 빨리 가려면 Play 전에 `SpawnPoint`의 x를 150으로 바꿔 두고 구간 3의 구덩이에 떨어진다(끝나면 3으로 되돌린다). 이제 구간 6~9까지 이어서 갈 수 있으니, 구간 7의 터널에서 Task 7의 천장 확인도 해 본다.

- [x] **Step 6: 마무리하고 커밋한다**

과제 두 가지(1은 Unity, 2는 VS Code에서 게임 화면 보기):
1. 9칸 선반 앞(x 151.5, y 0.25)에 `Spring.prefab`을 하나 더 놓고 Launch Height를 12로 바꿔 차이를 본다(설계 12.4). 놓을 때 Scene 창의 Grid Snapping을 켜 두면 칸에 맞춰 놓인다. 씬은 저장하지 않는다. 씬을 다시 만들면 이 스프링은 지워진다.
2. 스프링 꼭대기 사진을 비교한다. `unity command start`로 Play를 시작하고, 스프링 A에서 튕겨 가장 높이 올라갔을 때 ⌘⇧P로 멈춰 `unity command game_view --output-path Recordings/task10-spring10.png`로 찍는다. 새 스프링에서도 같은 방법으로 `Recordings/task10-spring12.png`를 찍고, 나란히 열어 9칸 선반 윗면과 발 높이를 비교한다.

```bash
git add -A
git commit -m "feat: add springs that launch to an exact height"
```

---

### Task 11: 내려찍기

설계 7.6을 만든다.

**Files:**
- Modify: `Assets/_Project/Scripts/Player/PlayerMovement.cs`, `Assets/_Project/Tests/PlayMode/PlayerControllerTests.cs`, `Assets/_Project/Tests/PlayMode/SpringTests.cs`
- Create: `Assets/_Project/Tests/EditMode/PlayerMovementGroundPoundTests.cs`

**Interfaces:**
- Consumes: `LaunchBySpring`(Task 10), `ResetToAirborne`(Task 5)
- Produces: 공개 형식은 그대로다. `CanShoot`이 내려찍기 세 상태에서 false가 되고, `ResetToAirborne`이 내려찍기 상태와 타이머까지 비운다.

- [x] **Step 1: 실패하는 테스트를 쓴다**

시간은 `DownPressed`를 넣은 스텝부터 센다. 공중에서 시작한다(`FakeBody` 위치 (0, 10), 땅 상태로 만들지 않는다).

```csharp
[Test] // 설계 PlayerMovement 테스트 12(경계 앞뒤 스텝에서 확인)
public void GroundPound_HoversThenFallsAt30()
{
    FakeBody.Step(movement, body, new PlayerIntent { DownPressed = true });
    FakeBody.Step(movement, body, new PlayerIntent { MoveX = 1 }, steps: 6);   // 0.14초까지
    Assert.That(movement.Velocity, Is.EqualTo(Vector2.zero));
    Assert.That(movement.CanShoot, Is.False);
    FakeBody.Step(movement, body, new PlayerIntent { MoveX = 1 }, steps: 2);   // 0.18초
    Assert.That(movement.Velocity.x, Is.EqualTo(0f));
    Assert.That(movement.Velocity.y, Is.EqualTo(-30f).Within(0.01f));
}
```

| 테스트 | 진행 | 확인 |
|---|---|---|
| `GroundPoundLanding_BlocksMoveAndJumpUntil0_1s`(테스트 13) | 착지 뒤 매 스텝 오른쪽과 `JumpPressed`를 넣는다 | 0.08초까지 vx = 0·vy = 0, 0.12초에는 vx > 0·vy > 0 |
| `JumpPressedDuringLandStun_IsBuffered`(설계 7.6) | 착지 0.06초 뒤에 점프를 한 번 누른다 | 0.12초까지 점프한다(vy > 20) |
| `GroundPound_KeepsFacing`(설계 7.2) | 오른쪽을 보다가 내려찍기 중에 왼쪽을 누른다 | Facing = 1 |
| `DownOnGround_DoesNothing`(설계를 쓰며 정한 것) | 땅에서 `DownPressed` | State = Grounded, 속도 변화 없음 |
| `ResetToAirborne_ClearsGroundPoundState`(Review Focus 5) | ① GroundPoundFall 중 ② GroundPoundHover 중에 `ResetToAirborne` | ① Airborne, 속도 0, `CanShoot`, 다음 스텝에 오른쪽 입력으로 vx > 0 ② 다음 스텝부터 중력으로 vy < 0 |
| `GroundPoundAt30_DoesNotPassThroughThinFloor`(PlayMode, 설계 몸 테스트 6) | 두께 1 바닥 위 높이 10에서 내려찍기 | 바닥 윗면에 서고 State = GroundPoundLand |
| `GroundPoundOntoSpring_LaunchesWithoutStun`(PlayMode, 설계 7.5) | 스프링 위로 내려찍기 | 스프링에 닿은 스텝이 끝났을 때 State = Airborne(경직 없음), 발 최고 높이 - 0.5 = 10(오차 0.1) |

- [x] **Step 2: 테스트를 돌려 실패를 확인한다**

Run: `tools/unity.sh test EditMode && tools/unity.sh test PlayMode` → Expected: 내려찍기 테스트들 FAIL

- [x] **Step 3: 내려찍기를 만든다**

- Airborne에서 `DownPressed` → GroundPoundHover(속도 0, 중력 없음, `_stateTimer = groundPoundHoverTime`). `_stateTimer`도 `CalculateStep` 처음에 dt씩 줄인다.
- Hover: 타이머가 끝나면 GroundPoundFall. Fall: vx = 0, vy = -`groundPoundFallSpeed`, 좌우 입력 무시.
- `ApplyMoveResult`: Fall 중 `IsGrounded`면 GroundPoundLand(속도 0, `_stateTimer = groundPoundLandTime`). Hover 중에는 땅 결과를 무시한다.
- Land: 이동과 점프가 없다. 타이머가 끝나면 Grounded가 되고 같은 스텝에 점프 버퍼를 확인한다.
- 세 상태 모두 `Facing`을 바꾸지 않고 `CanShoot = false`. `WantsGroundStick`은 GroundPoundLand에서도 true다(설계 6.3).
- `LaunchBySpring`은 내려찍기 상태를 풀고(설계 7.5), `ResetToAirborne`은 내려찍기 상태와 `_stateTimer`를 비운다.

- [x] **Step 4: 테스트를 돌려 통과를 확인한다**

Run: `tools/unity.sh test EditMode && tools/unity.sh test PlayMode` → Expected: 둘 다 `failed=0`

- [x] **Step 5: 플레이로 확인한다**

사용자: 스프링 B(x 163)로 14칸 선반에 올라, 구간 6으로 뛰어내리며 아래 키(↓ 또는 S)를 눌러 내려찍기의 정지·낙하·착지 경직을 본다. 스프링 위로도 내려찍어 본다.

- [x] **Step 6: 마무리하고 커밋한다**

과제 두 가지(1은 Unity, 2는 VS Code에서 게임 화면 보기와 테스트 돌리기):
1. `DefaultMovementSettings`의 `groundPoundHoverTime`을 0.3으로 바꿔 느낌을 본다. 공중 정지 중에 ⌘⇧P로 멈춰 `unity command game_view --output-path Recordings/task11-hover.png`로 찍고 VS Code에서 연다. 끝나면 0.15로 되돌린다.
2. Unity를 닫고 VS Code에서 `MovementSettings.cs`의 `groundPoundHoverTime` 시작 값을 0.3f로 바꿔 저장한 뒤, VS Code 터미널에서 `tools/unity.sh test EditMode`를 돌린다. 어느 테스트가 왜 실패하는지 확인하고 0.15f로 되돌린다. 에셋의 값은 그대로인데 테스트가 깨지는 이유도 생각해 본다(테스트는 코드의 시작 값으로 새 설정을 만든다).

```bash
git add -A
git commit -m "feat: add ground pound with hover, fall and landing stun"
```

---

### Task 12: 쏘기

설계 7.7과 6.4의 6번을 만든다.

**Files:**
- Create: `Assets/_Project/Scripts/Objects/Bullet.cs`, `Assets/_Project/Scripts/Player/PlayerShooter.cs`, `Assets/_Project/Tests/PlayMode/ShootingTests.cs`
- Modify: `PlayerController.cs`(`[RequireComponent(typeof(PlayerShooter))]`, 6.4의 6번), `TestWorld.cs`(`CreateBulletTemplate`, `CreatePlayer`에 PlayerShooter 설정), `PrefabBuilder.cs`(`Bullet.prefab`, Player에 PlayerShooter), `TestRangeTests.cs`

**Interfaces:**
- Consumes: `PlayerMovement.CanShoot`·`Facing`(Task 4·11), `KinematicMover.Position`(Task 2)
- Produces:

```csharp
[RequireComponent(typeof(Rigidbody2D))]
public class Bullet : MonoBehaviour
{
    public void Configure(LayerMask groundMask);
    public void Launch(int direction);   // [SerializeField] _speed 40, _lifetime 0.45
}

public class PlayerShooter : MonoBehaviour
{
    public void Configure(Bullet bulletPrefab, LayerMask groundMask);
    public void Tick(bool wantsToFire, int facing, Vector2 origin, float dt); // [SerializeField] _fireInterval 0.15, _muzzleOffset (0.6, 0.15)
}

// TestWorld에 추가: 비활성 총알 템플릿. PlayerShooter는 복제한 뒤 SetActive(true)한다
public static Bullet CreateBulletTemplate();
```

- [x] **Step 1: 실패하는 테스트를 쓴다**

```csharp
[UnityTest] // 설계 몸 테스트 11
public IEnumerator ShootingWhileTouchingWall_CreatesNoBullet()
{
    TestWorld.CreateBox(new Rect(-10, -1, 20, 1));
    TestWorld.CreateBox(new Rect(1, 0, 1, 5));   // 몸 가운데(x 0.5)와 총구(x 1.1) 사이 x = 1에 벽 면
    var input = new FakeIntentSource { Next = new() { FireHeld = true } };
    TestWorld.CreatePlayer(new Vector2(0.5f, 0.75f), input);
    yield return TestWorld.WaitFixedSteps(10);
    Assert.That(Object.FindObjectsByType<Bullet>(FindObjectsSortMode.None), Is.Empty);
}
```

| 테스트 | 준비와 진행 | 확인 |
|---|---|---|
| `Bullet_DisappearsWhenHittingWall`(테스트 10) | x 3.2에 두께 0.1인 벽, 한 발 쏜다(한 스텝에 0.8칸 가서 끝점만 보면 지나친다) | 5스텝 안에 사라지고, 사라지기 전까지 x가 벽 면을 넘지 않는다 |
| `Bullet_DisappearsAfterLifetime`(테스트 10) | 벽 없이 한 발 쏜다 | 0.40초에는 있고 0.50초에는 없다 |
| `HoldingFire_FiresImmediatelyThenAbout0_15sApart`(설계 7.7) | 쏘기를 계속 누른다 | 총알 수가 0.10초 1발, 0.22초 2발, 0.38초 3발 |
| `Bullet_DoesNotInheritPlayerSpeed`(설계 7.7) | 24로 대시하며 쏜다 | 총알이 한 스텝에 0.8칸(오차 0.01) 간다 |
| `Bullet_GoesInFacingDirection` | 왼쪽을 보고 쏜다 | 총구(왼쪽 0.6칸, 위 0.15칸)에서 나가 x가 줄어든다 |
| `HoldingFire_KeepsAverageIntervalOf0_15s`(2026-11-06 추가) | `Tick`을 3.1초 동안(156번) 바로 부른다 | 21발. 넘친 시간을 버려 간격이 0.16초가 되면 20발이다 |
| `HoldingFireDuringGroundPound_CreatesNoBullet`(2026-11-06 추가) | 공중에서 내려찍기를 시작하고 쏘기를 계속 누른다 | 총알이 없다 |
| `MissingBulletPrefab_LogsErrorAndDoesNotFire`, `MissingGroundMask_LogsErrorAndDisablesBullet`(설계 6.5) | 연결을 비운다 | 에러 로그, 컴포넌트 꺼짐. 꺼진 뒤 `Tick`을 불러도 예외가 없다 |
| `TestRange_BulletReachesSection8WallOnlyFromClose`(설계 10장 구간 8, TestRangePlayTests) | 실제 씬에서 x 205.5와 207.5에서 한 발씩 쏜다 | 총알이 간 가장 먼 x가 224 미만, 그다음 224~225 |
| `TestRange_PlayerShooterIsLinked`(TestRangeTests) | 씬 | PlayerShooter의 `_bulletPrefab`과 `_groundMask`가 채워져 있다 |

`PlayerMovement`의 `CanShoot`은 Task 11의 테스트가 맡고, 컨트롤러가 그 값을 쓰는지는 위의 `HoldingFireDuringGroundPound_CreatesNoBullet`가 본다.

- [x] **Step 2: 테스트를 돌려 실패를 확인한다**

Run: `tools/unity.sh test EditMode && tools/unity.sh test PlayMode` → Expected: 컴파일 실패(`Bullet`이 없음)

- [x] **Step 3: 쏘기를 만든다**

- `PlayerShooter.Tick`: 남은 대기 시간이 0보다 크면 dt만큼 줄인다. `wantsToFire`이고 대기 시간이 0 이하이면 총구 = `origin` + (`_muzzleOffset.x` × facing, `_muzzleOffset.y`). `Physics2D.Linecast(origin, 총구, groundMask)`가 막혀 있으면 만들지 않는다. 아니면 복제 → `SetActive(true)` → `Launch(facing)` 하고 대기 시간에 `_fireInterval`을 더한다. 남은 시간을 이어 받아야 스텝 단위 반올림 때문에 간격이 0.16초로 늘어나지 않는다.
- `Bullet.FixedUpdate`: 수명이 다하면 지운다. 이번 스텝 이동 거리(속도 × dt)를 `Physics2D.Raycast`로 검사해 닿으면 지우고, 아니면 자체 위치를 옮겨 `MovePosition`. `Awake`에서 Rigidbody2D를 Kinematic·Interpolate로 맞춘다.
- `PlayerController.FixedUpdate`의 5번 뒤: `shooter.Tick(intent.FireHeld && movement.CanShoot, movement.Facing, mover.Position, dt)`(설계 6.4의 6번).
- 연결 확인(설계 6.5): `PlayerShooter`는 `_bulletPrefab`이나 `_groundMask`가, `Bullet`은 `_groundMask`가 비면 에러 로그를 남기고 꺼진다. 꺼진 컴포넌트의 메서드도 불리므로 `Tick`은 꺼져 있으면 바로 돌아간다.
- `Bullet.prefab`: 루트(레이어 Bullet)에 Rigidbody2D와 Bullet(Ground 마스크). 자식 `Visual`은 Sphere(지름 0.25, `Bullet` 재질, 3D 충돌체 없음). Player에 PlayerShooter(`Bullet.prefab`, Ground)를 붙인다.

- [x] **Step 4: 생성기를 실행하고 테스트를 돌린다**

Run: `tools/unity.sh run Game.EditorTools.TestRangeBuilder.BuildAll`
Run: `tools/unity.sh test EditMode && tools/unity.sh test PlayMode` → Expected: 둘 다 `failed=0`

- [x] **Step 5: 플레이로 확인한다**

사용자: Play 전에 Hierarchy의 `Player`를 선택해 Inspector의 Position을 X 205.5, Y 0.75로 바꾼다(구간 8의 통로 끝, 벽 면 x 225까지 19.5칸). 쏘기(X 또는 K)를 누르고 있으면 총알이 벽 1.3칸 앞(x 223.7)에서 사라진다. 오른쪽으로 두 칸쯤 가면 벽에 닿아 사라진다. 벽에 붙어 쏘면 총알이 나오지 않는다. 끝나면 ⌘Z로 Position을 되돌린다.

- [x] **Step 6: 마무리하고 커밋한다**

과제 두 가지(1은 Unity, 2는 VS Code에서 게임 화면 보기):
1. Project 창에서 `Assets/_Project/Prefabs/Bullet`을 선택해 Inspector의 `Lifetime`을 0.6으로 바꾸고, x 205.5에서 쏘면 벽까지 닿는지 확인한 뒤 0.45로 되돌린다.
2. 시작 지점에서 서서 쏘기를 누른 채 ⌘⇧P로 멈추고 `unity command game_view --output-path Recordings/task12-stand.png`로 찍는다. ⌘⇧P로 풀고, 이번에는 오른쪽·대시·쏘기를 함께 누른 채 같은 방법으로 `Recordings/task12-dash.png`를 찍는다. VS Code에서 두 장을 나란히 열어 총알 사이 간격을 비교하고 왜 다른지 생각해 본다. 서서 쏘면 약 6칸(40 × 0.15), 대시하면 약 2.4칸((40 - 24) × 0.15)이다. 쏘는 사이에 캐릭터도 앞으로 가기 때문이다.

```bash
git add -A
git commit -m "feat: add shooting with fire rate, range and wall checks"
```

---

### Task 13: 손맛 다듬기와 1단계 마무리

**Files:**
- Modify: `Assets/_Project/Settings/DefaultMovementSettings.asset`(다듬은 값), `Assets/_Project/Scenes/TestRange.unity`(사용자가 더한 구간)
- Modify: `docs/superpowers/2026-11-03-cloud-handoff.md`(진행 상황), 이 계획(체크 표시와 다듬은 값 기록)

- [x] **Step 1: 전체 테스트를 돌린다**

Run: `tools/unity.sh test EditMode && tools/unity.sh test PlayMode` → Expected: 둘 다 `failed=0`

- [x] **Step 2: 직접 확인 목록을 함께 본다(설계 11.2)**

사용자가 테스트 맵을 처음부터 끝까지 달리며 11.2의 여덟 항목을 하나씩 통과·불통과로 답한다. 불통과 항목이 동작 오류면 그 오류를 재현하는 테스트를 먼저 쓰고 고친다. 느낌 문제면 Step 3에서 다룬다.

- [x] **Step 3: 숫자 모음으로 손맛을 다듬는다(설계 4장 완료 기준 3)**

`DefaultMovementSettings.asset`의 값만 바꿔 다듬는다. 코드의 시작 값과 테스트는 설계 7.1 값 그대로 둔다. 바꾼 값과 이유를 이 Step 아래에 표로 남긴다.

결과(2026-11-15): 바꾼 값 없음. 직접 확인 여덟 항목이 모두 통과해서 설계 7.1의 시작 값을 그대로 쓴다.

- [x] **Step 4: 과제: 테스트 맵에 구간 하나를 직접 추가한다(설계 12.4)**

사용자가 `Prefabs/Blocks`의 블록 조각을 `Ground` 아래에 놓아 도착 표시 앞에 구간 하나를 만든다(Scene 창 Grid Snapping 켜기, Task 6 과제 2와 같은 방법). 이 뒤로는 `TestRangeBuilder`로 씬을 다시 만들지 않는다(만든 구간이 지워진다).

- 자리: 사격 벽 뒤 x 227~235가 비어 있다. 도착 표시 `Finish`는 x 231.5에 있고 옮겨도 된다. 다른 자리에 만들 때는 실제 씬 테스트가 쓰는 곳을 비워 둔다: 시작 지점부터 x 40까지의 바닥 길, 구덩이 x 97~103(위쪽 전부), 경사 언덕 x 106~148, 사격 통로 x 205~225, 그리고 높이 4 벽 바로 위(x 83~84), 높이 6 벽 바로 위(x 91~92), 낮은 통로 안(x 190~205), 사격 벽 바로 위(x 225~227). 스프링을 더 놓으면 `TestRange_HasTwoSprings`가 실패하니 그때 테스트를 고친다.
- 놓는 법: Project 창의 조각을 Hierarchy의 `Ground` 위로 끌어다 놓고, Hierarchy에서 새로 생긴 것을 골라 Inspector에 숫자를 넣는다. Position은 직사각형의 가운데((왼쪽 끝 + 오른쪽 끝) ÷ 2, (아래 끝 + 위 끝) ÷ 2, 0), Scale은 (너비, 높이, 1)이다. 쐐기는 늘리지 않고 (왼쪽 끝 + 0.5, 아래 끝 + 0.5, 0)에 둔다. Project 창의 프리팹을 고른 채 값을 바꾸면 프리팹 원본이 바뀐다.
- 이번에는 씬을 저장한다(⌘S). Player를 잠깐 옮겨 시험했다면 (3, 0.8, 0)으로 되돌린 뒤 저장한다.
- VS Code 과제(게임 화면 보기와 테스트 돌리기, 2026-11-15 추가): 새 구간에서 `unity command game_view --output-path Recordings/task13-my-section.png`로 찍어 VS Code에서 연다. Unity를 저장하고 닫은 뒤 VS Code 터미널에서 `tools/unity.sh test EditMode`와 `tools/unity.sh test PlayMode`를 돌려 맵을 바꾼 뒤에도 통과하는지 본다.
- 결과(2026-11-15): 사용자가 도착 표시 왼쪽 칸에 `Block`(230.5, 0.5)을 놓고 그 위에 `Slope45_R`(230.5, 1.5)을 얹었다. 손으로 놓은 조각도 에디터가 합친 바닥 모양에 넣어 저장했다. 처음에는 `Block`이 `Ground` 밖(씬 최상위)에 놓여서, 합치기로 설정된 충돌체가 모두 `Ground` 아래에 있는지 보는 `TestRange_EveryMergedPieceIsUnderGround`를 더했다(그 씬 사본에서 실패, 고친 씬에서 통과). `Ground` 밖의 조각은 혼자서도 밟히지만 바닥 모양에 합쳐지지 않고 맵 범위(`LevelBounds`)에도 들어가지 않는다.

- [x] **Step 5: 완료 기준을 확인한다(설계 4장)**

1~4번은 Step 1~3의 결과로 확인한다. 5번(파일마다 무슨 일을 하는지 설명하기)은 사용자가 `Scripts/`의 파일을 하나씩 설명하고 Claude가 빠진 부분을 보충한다.

결과(2026-11-16): 1번과 4번은 Step 2의 직접 확인(끝까지 달리기, 1080p, 16:10)으로 통과했다. 2번은 selftest 5/5, EditMode 65/65, PlayMode 60/60이다. 3번은 Task 8·11 과제에서 `DefaultMovementSettings` 값만 바꿔 느낌이 달라지는 것을 봤다. 5번은 사용자가 15개 파일을 설명했고 다섯 군데(`PlayerIntent`, `IPlayerIntentSource`, `MovementSettings`, `KinematicMover`, `LevelBounds`)를 Claude가 보충했다. 이때 사용자 요청으로 '두뇌'라는 표현을 클래스 이름 `PlayerMovement`로 바꿨다.

- [x] **Step 6: 문서를 정리하고 커밋한다**

인수인계 문서의 진행 상황을 "1단계 완료"로 바꾸고 이 계획의 체크 표시를 맞춘다. 원하면 1단계 전체 diff(`git diff main...feature/movement-prototype`)로 ChatGPT 리뷰를 한 번 더 받는다.

```bash
git add -A
git commit -m "chore: tune movement settings and close out stage 1"
```

결과(2026-11-16): 바꾼 숫자가 없어 제목을 `chore: close out stage 1 with a hand-built map section`으로 했고, `git add -A` 대신 경로를 하나씩 적었다(`.claude/`는 넣지 않는다). 브랜치 전체 리뷰는 새 리뷰어(서브에이전트)로 한다.

- [ ] **Step 7: 사용자 허락을 받은 뒤 main에 병합한다**

```bash
git switch main
git merge --no-ff feature/movement-prototype
```
