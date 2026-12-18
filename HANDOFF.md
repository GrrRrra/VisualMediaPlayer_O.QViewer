# VisualMediaPlayer_O.QViewer — History, Checklist, Handoff & Conventions

> **최종 업데이트**: 2026-12-18  
> **프로젝트**: `VisualMediaPlayer_O.QViewer` (`VisualVideoEditor_Project`)  
> **목표 로드맵**: 1단계 기존 C# WinForms 코드 정리 및 버그 수정 → 2단계 CapCut 스타일 영상 편집기로 리빌드

---

## 1. 프로젝트 개요

전공 수업 프로젝트로 제작했던 C# WinForms 기반 MP4 미디어 플레이어 및 오디오(MP3) 추출 도구입니다. 원래 CapCut / Adobe Premiere 형태의 영상 편집기를 목표로 했으나, FFmpeg 연동·스레딩·프로젝트 구성 문제로 실행 단계에서 중단되었던 프로젝트를 정리하고 리빌드를 준비하는 단계입니다.

### 현재 기술 스택 (Legacy WinForms)
- **언어 / 런타임**: C# / .NET Framework 4.8 (`WinExe`, `AnyCPU`)
- **UI**: Windows Forms + `MetroModernUI` (`MetroFramework` 1.4.0.0)
- **영상 재생**: `LibVLCSharp` 3.9.1 + `LibVLCSharp.WinForms` 3.9.1 (+ `libvlc` 네이티브 바이너리)
- **오디오 추출**: 외부 `ffmpeg.exe` 프로세스 호출
- **참조 방식**: 프로젝트 루트 `lib/` 폴더의 로컬 DLL 직접 참조

### 현재 디렉토리 구조
```text
VisualMediaPlayer_O.QViewer/
├── .gitignore
├── App.config
├── HANDOFF.md                         # 본 문서
├── VisualVideoEditor_Project.csproj
├── VideoEditorException.cs            # 커스텀 예외 클래스
├── lib/                               # 관리형 참조 DLL (LibVLCSharp, MetroFramework 등)
├── Properties/                        # AssemblyInfo, Resources, Settings
├── Resources/                         # 재생/일시정지 아이콘 리소스
└── VideoPlayer/
    ├── Program.cs                     # 진입점 (LoginForm 실행)
    ├── Account/
    │   ├── AccountUser.cs             # UserInfo 상속, 즐겨찾기 추가/삭제
    │   ├── UserInfo.cs                # Properties.Settings + favorites.txt 관리
    │   ├── LoginForm.cs/.Designer.cs/.resx
    │   ├── CreateAccount.cs/.Designer.cs/.resx
    │   └── Interface/
    │       ├── IUserInfo.cs
    │       └── IFavoriteInfo.cs
    └── Forms/
        ├── MainForm.cs/.Designer.cs/.resx      # 메인 플레이어 & 오디오 추출
        ├── MyMediaList.cs/.Designer.cs/.resx   # 즐겨찾기 목록
        └── CurrentTimeForm.cs/.Designer.cs/.resx # 별도 스레드 시계 팝업
```

---

## 2. 작업 히스토리 (History & Git Log)

### 2.1 Git 커밋 이력
| 커밋 | 날짜 | 작성자 | 내용 |
| :--- | :--- | :--- | :--- |
| `8311606` | 2024-12-09 | Grrrrra | `Initial commit` — `README.md` 2줄만 커밋됨 (`# VisualMediaPlayer_O.QViewer` / `mp4영상을 mp3로 분리시킬 수 있는 미디어 플레이어`) |
| `1f85ec9` | 2026-12-18 | Local | `C001 fix: WinForms 프로젝트 구조 정리 및 핵심 런타임 버그 수정` — FFmpeg C 소스 정리, `.csproj` 정비, 계정/VLC/타임라인/FFmpeg/스레드 버그 수정 반영 |

> **참고**: 실제 WinForms 프로젝트 소스 파일 전체는 그동안 한 번도 커밋되지 않은 `untracked` 상태였으며, 추후 FFmpeg C 소스코드 전체가 루트에 풀리면서 원본 `README.md`도 덮어씌워져 있었습니다.

### 2.2 원본 프로젝트 분석 (실행 실패 원인 진단)
1. **크로스 스레드 UI 예외**: `LibVLC`의 `Playing` 이벤트(백그라운드 스레드)에서 `Invoke` 없이 UI 컨트롤 직접 접근 + `PlayVideo()` 호출마다 이벤트 핸들러 중복 등록.
2. **타임라인 100초 고정 버그**: `mediaTrackBar.Maximum`을 영상 길이로 갱신하지 않아 기본값 `100`에서 멈춤.
3. **FFmpeg 오디오 추출 실패 & 프리징**: `ffmpeg.exe` 미존재 시 예외 미처리 + UI 스레드에서 동기 `WaitForExit()` 및 `stdout`/`stderr` 순차 읽기로 프리징/데드락 위험.
4. **회원가입/로그인 로직 오류**: `UserInfo` 프로퍼티 setter가 `Properties.Settings.Default`를 즉시 덮어쓰는 구조 + `CreateAccount`의 `!userInfo.IsUserExists(...)` 조건 반전 + `LoginForm`이 회원가입 직후 최신 설정을 재로드하지 않음.
5. **다중 창 리소스 충돌**: `_libVLC`, `_mp`가 `static`으로 선언되어 "새 프로젝트" 실행 시 창 간 충돌 및 조기 해제 발생.
6. **프로젝트 구성 오염**: 루트에 FFmpeg C 소스코드 원본 전체 혼재, `..\packages` 누락, `SettingsForm.cs` 미등록, `libvlc.dll` 중복 선언, `CurrentTimeForm` 종료 시 스레드 미중지.

### 2.3 이번 세션 변경 내역 (2026-12-18)
- **프로젝트 구조 정리**
  - 루트에 섞여 있던 FFmpeg C 소스 디렉토리(`compat`, `doc`, `ffbuild`, `fftools`, `libav*`, `libpostproc`, `libsw*`, `presets`, `tests`, `tools`) 및 관련 문서/라이선스/빌드 파일 삭제.
  - 빈 잔여 폴더(`System/`, `최종+수정본/`), 미사용 파일(`XMLFile.xml`, `packages.config`, `SettingsForm.*`, `VideoPlayer/Forms/VLC/`) 정리.
  - `.gitignore` 신규 생성 (`.vs/`, `bin/`, `obj/`, `packages/`, `favorites.txt`, `userInfo.txt` 등 제외).
  - `VisualVideoEditor_Project.csproj` 정리: 미사용 패키지/중복 항목 제거, `lib/` 로컬 DLL 참조로 정비.
- **버그 수정**
  - `VideoPlayer/Account/UserInfo.cs`: 프로퍼티를 일반 자동 프로퍼티로 분리하고 `LoadUserInfo()` / `Save()` / `Reset()`이 `Properties.Settings.Default`와 명확히 동기화되도록 수정.
  - `VideoPlayer/Account/CreateAccount.cs`: 중복 회원 검사 조건 반전(`!`) 수정, 가입 완료 후 로그인 폼 복귀, `catch` 시 크래시 대신 `MessageBox` 안내.
  - `VideoPlayer/Account/LoginForm.cs`: 로그인 검증 시 `userInfo.LoadUserInfo()` 호출하여 회원가입 직후 로그인 가능하도록 수정.
  - `VideoPlayer/Forms/MainForm.cs`:
    - `_libVLC`, `_mp`를 인스턴스 필드로 변경.
    - `Playing`, `LengthChanged` 이벤트를 초기화 시 1회 등록하고 `BeginInvoke`로 크로스 스레드 안전하게 UI 업데이트.
    - `mediaTrackBar.Maximum`을 영상 길이(초)로 동적 설정.
    - `Media` 객체를 `using`으로 감싸 메모리 누수 방지.
    - `KeyPreview = true` 설정 및 `urlTextBox.Focused` 예외 처리로 Space 재생/일시정지 정상화.
    - `ExtractAudioAsync`로 비동기화(`ReadToEndAsync` 병렬 읽기 + `Task.Run(WaitForExit)` + `Win32Exception` 안내).
    - 마지막 `MainForm` 종료 시 숨겨진 `LoginForm`을 함께 닫아 백그라운드 프로세스 잔류 방지.
    - `UpdateTimeline` 예외 시 앱 크래시 방지(`Debug.WriteLine`).
  - `VideoPlayer/Forms/CurrentTimeForm.cs`: `volatile bool _running`, `FormClosing` 스레드 중지, `BeginInvoke` + `Join(1500)` 타임아웃 적용.
  - `VideoPlayer/Forms/MyMediaList.cs`: `currentUser?.Favorites` null 방어 추가.

---

## 3. 체크리스트 (Checklist)

### 3.1 WinForms 정리 & 버그 수정 (Phase 1)
- [x] 프로젝트 전체 코드 분석 및 실행 실패 원인 파악
- [x] FFmpeg C 소스코드 원본 및 미사용 파일/빈 폴더 제거
- [x] `.gitignore` 생성 및 `.csproj` 참조 정리 (`lib/` 로컬 DLL 참조)
- [x] 계정(`UserInfo`, `CreateAccount`, `LoginForm`) 로직 버그 수정
- [x] `MainForm` 크로스 스레드, 타임라인 최대값, `static` VLC, `Media` 누수, 비동기 FFmpeg 추출 수정
- [x] `CurrentTimeForm` 스레드 종료 및 `MyMediaList` null 방어 수정
- [ ] **MSBuild 빌드 검증** (`VisualVideoEditor_Project.csproj` Debug/Release 컴파일 확인)
- [ ] **실제 실행 테스트 (수동 QA)**
  - [ ] 회원가입 → 초기화 → 재가입 → 로그인 정상 동작 확인
  - [ ] MP4 열기 / 드래그 앤 드롭 / 경로 입력 재생 및 100초 이상 영상 타임라인 스크러빙 확인
  - [ ] Space 키 재생/일시정지 및 `urlTextBox` 입력 중 Space 간섭 없음 확인
  - [ ] "새 프로젝트" 다중 창 열기/닫기 및 마지막 창 종료 시 프로세스 완전 종료 확인
  - [ ] `ffmpeg.exe` 있을 때 MP3 추출 성공 / 없을 때 안내 팝업 확인
  - [ ] `CurrentTimeForm` 열기/중지/재개/닫기 시 예외 없음 확인
- [ ] **Git 정리 및 커밋**: `README.md` 복원(또는 신규 작성) 후 정리된 WinForms 안정화 버전 커밋 및 태그/브랜치 분리

### 3.2 CapCut 스타일 편집기 리빌드 준비 (Phase 2 — 예정)
- [ ] 타겟 기술 스택 확정 (후보: **Electron / Tauri + React/TypeScript + FFmpeg** 또는 **WPF/Avalonia + FFmpeg**)
- [ ] 핵심 MVP 기능 범위 정의
  - [ ] 멀티트랙 타임라인 (비디오/오디오/자막 트랙, 줌/스크러빙)
  - [ ] 컷 편집 (분할 Split, 트리밍 Trim, 삭제, 순서 변경)
  - [ ] 실시간 프리뷰 재생 엔진
  - [ ] 기본 자막/텍스트 오버레이 및 간단한 필터/트랜지션
  - [ ] FFmpeg 기반 프로젝트 내보내기(Export: 해상도/코덱/진행률 표시)
- [ ] 프로젝트 저장 포맷 설계 (JSON 기반 타임라인/클립 메타데이터)

---

## 4. 인수인계 (Handoff)

### 4.1 현재 Git / 워킹 트리 상태 주의사항
- `README.md`는 초기 커밋(`8311606`) 원본으로 복원되어 유지되고 있으며, WinForms 정리 및 버그 수정본은 `C001` (`1f85ec9`), 본 문서는 `C002`로 커밋됩니다.
- 향후 모든 커밋은 아래 **5.3 Git & 저장소 관리 규약**에 따라 `C003`부터 순차 번호를 이어서 작성합니다.

### 4.2 빌드 및 실행 환경 요구사항
1. **빌드 도구**: Visual Studio 2022 MSBuild 확인됨  
   `C:\Program Files\Microsoft Visual Studio\2022\Professional\MSBuild\Current\Bin\MSBuild.exe`
   ```powershell
   & "C:\Program Files\Microsoft Visual Studio\2022\Professional\MSBuild\Current\Bin\MSBuild.exe" VisualVideoEditor_Project.csproj /p:Configuration=Debug /nologo
   ```
2. **LibVLC 네이티브 런타임**:
   - `lib/`에는 관리형 DLL(`LibVLCSharp.dll` 등)만 들어 있습니다.
   - 실행 시 `bin\Debug\libvlc\win-x64\` (또는 `win-x86`)에 `libvlc.dll`, `libvlccore.dll`, `plugins/`가 존재해야 합니다. 현재 `bin\Debug\libvlc\`에 남아 있으나, `bin/`을 삭제하고 클린 빌드할 경우 `VideoLAN.LibVLC.Windows` 패키지를 복원하거나 네이티브 DLL을 복사해 두어야 합니다.
3. **FFmpeg 런타임**:
   - MP3 오디오 내보내기 기능은 시스템 `PATH` 또는 실행 파일과 같은 폴더의 `ffmpeg.exe`를 사용합니다.

### 4.3 알려진 잔여 개선 포인트 (선택적)
- `MainForm.Designer.cs`의 `lblState` 컨트롤이 `this.Controls`에 추가되어 있지 않아 화면에 표시되지 않습니다(기능 오류는 없으나 상태 텍스트를 보이게 하려면 배치 필요).
- `UserInfo`는 `Properties.Settings` 기반 단일 계정 구조입니다(다중 계정이 필요하면 JSON/SQLite로 전환).
- `MyMediaList`에서 항목 더블클릭 시 현재는 `txtVideoPath`에 경로만 채워지며, `MainForm`으로 바로 재생하는 이벤트 연동은 미구현 상태입니다.

---

## 5. 개발 및 협업 규약 (Conventions & Rules)

### 5.1 설계 & 코드 원칙 (Minimalism / YAGNI)
1. **YAGNI**: 당장 필요하지 않은 추측성 기능이나 과도한 추상화를 추가하지 않습니다.
2. **재사용 우선**: 기존 코드베이스 패턴과 .NET 표준 라이브러리를 우선 활용합니다.
3. **의존성 최소화**: 새 외부 패키지/라이브러리는 명확한 필요가 있을 때만 추가합니다.
4. **안전성 타협 금지**: 입력값 검증, 예외 처리, 리소스 해제(`Dispose`), 데이터 손실 방지는 생략하지 않습니다.

### 5.2 C# WinForms & LibVLC 코딩 규약
- **UI 스레드 규칙**: LibVLC 이벤트(`Playing`, `LengthChanged` 등)나 백그라운드 스레드에서 UI를 갱신할 때는 반드시 `IsDisposed`/`IsHandleCreated` 확인 후 **`BeginInvoke`**를 사용합니다(`Invoke` 동기 호출은 LibVLC `Stop`/`Dispose` 시 데드락 위험).
- **리소스 생명주기**:
  - `LibVLC`, `MediaPlayer`는 절대 `static`으로 두지 않고 폼 인스턴스 단위로 생성/해제합니다.
  - `Media` 객체는 `using` 블록으로 감싸 즉시 해제합니다.
  - 이벤트 핸들러(`+=`)는 초기화 시 1회만 등록하고 해제 시(`-=`) 반드시 제거합니다.
- **외부 프로세스(FFmpeg) 호출 규칙**:
  - UI 스레드에서 `WaitForExit()`를 동기 호출하지 않고 `async/await`로 비동기 처리합니다.
  - `StandardOutput`과 `StandardError`를 리다이렉트할 경우 반드시 동시에 비동기(`ReadToEndAsync`)로 읽어 파이프 버퍼 데드락을 방지합니다.
  - 실행 파일 미존재(`Win32Exception`)를 별도로 처리해 사용자에게 원인을 안내합니다.

### 5.3 Git & 저장소 관리 규약
- **커밋 금지 대상**: 빌드 산출물(`bin/`, `obj/`, `.vs/`), 런타임 사용자 데이터(`favorites.txt`, `userInfo.txt`), 서드파티 라이브러리 소스코드 원본(예: FFmpeg C 소스).
- **필수 커밋 메시지 규약 (`C001` 순번 + 키워드 + 요약 + 본문 상세)**:
  - 모든 커밋은 **`C001`부터 시작하는 순차 커밋 번호**를 반드시 포함하며, 직전 커밋을 `git log`로 확인해 1씩 증가시킵니다(`C001`, `C002`, `C003`, ...).
  - 제목은 `C번호` + `keyword` + `수정된 내용 요약` 형식으로 작성합니다.
  - 본문(Body)은 제목 아래 한 줄을 비우고, **각각 어떤 내용을 수정했는지** 항목별 불릿(`-`)으로 구체적으로 기록합니다.

  **커밋 메시지 템플릿**:
  ```text
  C001 <keyword>: <수정된 내용 요약>

  - <수정된 파일/영역 1>: <구체적인 수정 내용>
  - <수정된 파일/영역 2>: <구체적인 수정 내용>
  ```

  **허용 키워드 (`keyword`)**:
  - `feat`: 새로운 기능 구현
  - `add`: 신규 파일, 문서, 리소스, 설정 추가
  - `fix`: 버그 및 런타임 오류 수정
  - `refactor`: 기능 변화 없는 코드 구조 개선
  - `chore`: 빌드 설정, `.gitignore`, 불필요 파일 정리
  - `docs`: 문서(`README.md`, `HANDOFF.md` 등) 작성 및 수정

  **작성 예시**:
  ```text
  C001 fix: WinForms 프로젝트 구조 정리 및 핵심 런타임 버그 수정

  - 프로젝트 구조: 루트의 FFmpeg C 소스코드 및 미사용 파일 제거, .gitignore 추가, .csproj lib/ 로컬 참조 정비
  - Account(UserInfo, CreateAccount, LoginForm): 설정 동기화 분리, 중복 가입 조건 반전 수정, 가입 직후 로그인 재로드 추가
  - MainForm: static LibVLC 인스턴스화, BeginInvoke 크로스 스레드 처리, 타임라인 최대값 설정, FFmpeg 비동기 추출 적용
  - CurrentTimeForm / MyMediaList: 폼 종료 시 백그라운드 스레드 중지 처리 및 null 방어 추가
  ```
- **브랜치 전략 (리빌드 전환 시)**:
  - WinForms 안정화 완료 시 `legacy-winforms` 태그 또는 브랜치로 보존
  - CapCut 스타일 리빌드는 별도 브랜치(예: `feat/rebuild-editor`) 또는 명확한 디렉토리 분리 후 진행
