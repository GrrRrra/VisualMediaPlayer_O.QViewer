using LibVLCSharp.Shared;
using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using MetroFramework.Forms;
using OQCore.FFmpeg;
using VisualVideoEditor_Project.VideoEditor.Forms;
using VisualVideoEditor_Project.VideoEditor.Account;
using VisualVideoEditor_Project.Exceptions;

namespace VisualVideoEditor_Project
{
    public partial class MainForm : MetroForm
    {
        private readonly LoginForm loginForm; // 로그인 폼 인스턴스
        private readonly string username; // 사용자 이름 저장
        private readonly FfmpegRunner _ffmpegRunner = new FfmpegRunner();

        private LibVLC _libVLC;
        private MediaPlayer _mp;

        private TimeSpan videoDuration; // 비디오의 총 길이
        private double currentTime; // 현재 재생 시간

        private Timer timelineTimer; // 타임라인 업데이트 타이머
        private string videoPath; // 비디오 파일 경로
        private bool isVideoLoaded = false; // 비디오가 로드되었는지 확인하는 변수
        private AccountUser currentUser; // 현재 사용자 정보

        public MainForm() // 기본 생성자 호출
        {
            InitializeComponent();
            this.KeyPreview = true; // 폼 레벨에서 단축키(Space 등) 수신
            InitializeLibVLC(); // LibVLC 초기화
            InitializeDragAndDrop(); // 드래그 앤 드롭 초기화
            InitializeStudioBridgeMenu(); // 신버전 O.Q Studio 연동 메뉴 추가
        }

        public MainForm(AccountUser user, LoginForm loginForm) : this() // 기본 생성자 호출
        {
            this.currentUser = user; // 사용자 정보를 설정
            this.username = user?.Username; // 사용자 이름 저장
            this.loginForm = loginForm; // 로그인 폼 인스턴스 저장
            SetGreetingMessage(); // 인사 메시지 설정
            InitializeTimelineTimer(); // 타임라인 업데이트 타이머 초기화
            this.KeyDown += MainForm_KeyDown; // KeyDown 이벤트 핸들러 추가
        }

        private void InitializeTimelineTimer()
        {
            timelineTimer = new Timer
            {
                Interval = 1000 // 1초 간격
            };
            timelineTimer.Tick += TimelineTimer_Tick; // 타이머 Tick 이벤트 핸들러 추가
            timelineTimer.Start(); // 타이머 시작
        }

        private void MainForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            // 타이머 중지
            timelineTimer?.Stop();
            timelineTimer?.Dispose();
            DisposeMediaPlayer(); // MediaPlayer 및 LibVLC 자원 해제

            // 다른 MainForm이 열려있지 않으면 숨겨진 LoginForm도 닫아 프로세스 정상 종료
            int otherMainForms = 0;
            foreach (Form f in Application.OpenForms)
            {
                if (f is MainForm && f != this)
                {
                    otherMainForms++;
                }
            }
            if (otherMainForms == 0 && loginForm != null && !loginForm.IsDisposed)
            {
                loginForm.Close();
            }
        }

        private void InitializeStudioBridgeMenu()
        {
            var openStudioItem = new ToolStripMenuItem("O.Q Studio(신버전)에서 편집");
            openStudioItem.Click += (s, e) => LaunchModernStudio();
            설정ToolStripMenuItem.DropDownItems.Add(new ToolStripSeparator());
            설정ToolStripMenuItem.DropDownItems.Add(openStudioItem);
        }

        private void LaunchModernStudio()
        {
            try
            {
                string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                string[] candidates =
                {
                    Path.GetFullPath(Path.Combine(baseDir, @"..\..\OQEditor\bin\Debug\net9.0\OQEditor.exe")),
                    Path.GetFullPath(Path.Combine(baseDir, @"..\..\OQEditor\bin\Release\net9.0\OQEditor.exe")),
                    Path.GetFullPath(Path.Combine(baseDir, "OQEditor.exe"))
                };

                string studioExe = null;
                foreach (string candidate in candidates)
                {
                    if (File.Exists(candidate))
                    {
                        studioExe = candidate;
                        break;
                    }
                }

                if (studioExe == null)
                {
                    MessageBox.Show("OQEditor.exe를 찾을 수 없습니다. 솔루션에서 OQEditor 프로젝트를 먼저 빌드해 주세요.", "O.Q Studio 연동", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                string args = !string.IsNullOrWhiteSpace(videoPath) && File.Exists(videoPath)
                    ? $"--open \"{videoPath}\""
                    : string.Empty;

                if (!string.IsNullOrWhiteSpace(currentUser?.UserId))
                {
                    args = string.IsNullOrEmpty(args)
                        ? $"--user \"{currentUser.UserId}\""
                        : $"{args} --user \"{currentUser.UserId}\"";
                }

                Process.Start(new ProcessStartInfo
                {
                    FileName = studioExe,
                    Arguments = args,
                    WorkingDirectory = Path.GetDirectoryName(studioExe),
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show($"O.Q Studio 실행 중 오류가 발생했습니다: {ex.Message}", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void InitializeDragAndDrop()
        {
            MainVideoView.AllowDrop = true; // MainVideoView가 드래그 앤 드롭을 허용하도록 설정
            MainVideoView.DragEnter += MainVideoView_DragEnter; // 드래그 진입 이벤트
            MainVideoView.DragDrop += MainVideoView_DragDrop;   // 드래그 드롭 이벤트
        }

        private void InitializeLibVLC()
        {
            try
            {
                Core.Initialize(); // LibVLC 초기화
                _libVLC = new LibVLC(); // LibVLC 인스턴스 생성
                _mp = new MediaPlayer(_libVLC); // MediaPlayer 인스턴스 생성
                _mp.Playing += OnPlaying; // Playing 이벤트 핸들러 1회 등록
                _mp.LengthChanged += OnLengthChanged; // 영상 길이 확정 시 UI 업데이트
                MainVideoView.MediaPlayer = _mp; // MediaPlayer를 MainVideoView에 설정
            }
            catch (Exception ex)
            {
                MessageBox.Show($"LibVLC 초기화 중 오류 발생: {ex.Message}", "초기화 오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void DisposeMediaPlayer()
        {
            if (_mp != null)
            {
                _mp.Playing -= OnPlaying;
                _mp.LengthChanged -= OnLengthChanged;
                MainVideoView.MediaPlayer = null;
                _mp.Dispose(); // MediaPlayer 자원 해제
                _mp = null; // 참조 해제
            }
            _libVLC?.Dispose(); // LibVLC 자원 해제
            _libVLC = null; // 참조 해제
        }

        private void SetGreetingMessage()
        {
            this.Text = $"안녕하세요! {username}님! QuickPlayer에 오신 것을 환영합니다!";
        }

        private void PlayVideo(string path)
        {
            videoPath = path; // 전달된 경로를 필드에 저장
            try
            {
                // LibVLC가 초기화되었는지 확인
                if (_libVLC == null || _mp == null)
                {
                    throw new VideoEditorException("LibVLC 또는 MediaPlayer가 초기화되지 않았습니다.");
                }

                // 비디오 경로가 유효한지 확인
                if (string.IsNullOrEmpty(videoPath) || !File.Exists(videoPath))
                {
                    throw new VideoEditorException("유효하지 않은 비디오 경로입니다.");
                }

                // Media 객체 생성 및 재생 후 해제 (LibVLC 내부에서 참조 복제)
                using (Media media = new Media(_libVLC, videoPath, FromType.FromPath))
                {
                    _mp.Play(media);
                }

                isVideoLoaded = true; // 비디오 로드 상태 업데이트
                btnVideoPlayStop.Text = "일시 정지";
            }
            catch (VideoEditorException vex)
            {
                MessageBox.Show(vex.Message, "사용자 정의 오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"비디오 재생 중 오류 발생: {ex.Message}", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void UpdateUIOnVideoLength(long lengthMs)
        {
            if (lengthMs > 0)
            {
                videoDuration = TimeSpan.FromMilliseconds(lengthMs);
                totalDurationLabel.Text = videoDuration.ToString(@"hh\:mm\:ss");
                mediaTrackBar.Maximum = Math.Max(1, (int)Math.Ceiling(videoDuration.TotalSeconds));
            }
            else
            {
                totalDurationLabel.Text = "00:00:00";
                mediaTrackBar.Maximum = 100;
            }
        }

        private void UpdateUrlTextBox(string path)
        {
            // URL 텍스트 박스에 비디오 경로를 표시하는 로직을 구현합니다.
            if (!string.IsNullOrEmpty(path))
            {
                urlTextBox.Text = path; // 비디오 경로를 URL 텍스트 박스에 설정
            }
            else
            {
                urlTextBox.Text = "유효한 경로가 아닙니다."; // 경로가 비어있거나 잘못된 경우 기본 메시지 표시
            }
        }

        private void OnPlaying(object sender, EventArgs e)
        {
            if (IsDisposed || !IsHandleCreated) return;
            long lengthMs = _mp?.Length ?? 0;
            BeginInvoke((MethodInvoker)(() =>
            {
                UpdateUIOnVideoLength(lengthMs);
                lblState.Text = "재생 중";
                btnVideoPlayStop.Text = "일시 정지";
                UpdateUrlTextBox(videoPath);
            }));
        }

        private void OnLengthChanged(object sender, MediaPlayerLengthChangedEventArgs e)
        {
            if (IsDisposed || !IsHandleCreated) return;
            long lengthMs = e.Length;
            BeginInvoke((MethodInvoker)(() => UpdateUIOnVideoLength(lengthMs)));
        }

        private void UpdateTimeline()
        {
            try
            {
                if (InvokeRequired)
                {
                    Invoke((MethodInvoker)UpdateTimeline);
                    return;
                }

                if (_mp != null && _mp.IsPlaying) // _mp가 null이 아닌지 확인
                {
                    currentTime = _mp.Time / 1000.0; // 현재 재생 시간을 double로 가져오기 (초 단위)

                    // 현재 시간의 범위를 확인하고 업데이트
                    if (mediaTrackBar != null && currentTime >= 0 && currentTime <= mediaTrackBar.Maximum)
                    {
                        mediaTrackBar.Value = (int)currentTime; // TrackBar 현재 위치 업데이트 (int로 변환)
                        currentTimeLabel.Text = TimeSpan.FromSeconds(currentTime).ToString(@"hh\:mm\:ss"); // 현재 시간 표시
                    }
                    else
                    {
                        Debug.WriteLine("mediaTrackBar가 null이거나 currentTime이 유효하지 않습니다.");
                    }
                }
                else
                {
                    Debug.WriteLine("_mp가 null이거나 재생 중이지 않습니다.");
                }
            }
            catch (AccessViolationException ex)
            {
                MessageBox.Show($"메모리 접근 오류 발생: {ex.Message}");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"타임라인 업데이트 중 오류 발생: {ex.Message}");
            }
        }

        private void TimelineTimer_Tick(object sender, EventArgs e)
        {
            UpdateTimeline(); // 타임라인 업데이트를 위한 메서드 호출
        }

        private void btnFavorites_Click(object sender, EventArgs e)
        {
            MyMediaList myMediaList = new MyMediaList(currentUser); // 현재 사용자 정보를 넘겨줌
            myMediaList.Show();
        }


        private void MainVideoView_DragDrop(object sender, DragEventArgs e)
        {
            // 드래그된 데이터가 파일인지 확인
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                // 드래그된 파일 경로를 문자열 배열로 가져옴
                string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);

                // 파일 배열이 비어있지 않은지 확인
                if (files.Length > 0)
                {
                    // 첫 번째 파일 경로를 사용하여 비디오 재생
                    PlayVideo(files[0]); // 첫 번째 파일 경로 가져오기
                }
            }
        }

        private void MainVideoView_DragEnter(object sender, DragEventArgs e)
        {
            // 드래그된 데이터가 파일인지 확인
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                // 드래그가 유효한 경우 복사 효과를 설정
                e.Effect = DragDropEffects.Copy; // 드래그 효과 설정
            }
            else
            {
                // 드래그된 데이터가 유효하지 않은 경우 드래그 효과 없음
                e.Effect = DragDropEffects.None; // 드래그 효과 없음
            }
        }

        private void btnVideoPlayStop_Click(object sender, EventArgs e)
        {
            TogglePlayPause();
        }

        private void TogglePlayPause()
        {
            if (_mp == null || !isVideoLoaded)
            {
                return;
            }

            if (_mp.IsPlaying)
            {
                _mp.Pause(); // 현재 재생 중이면 일시 정지
                lblState.Text = "일시 정지"; // 상태 레이블 업데이트
                btnVideoPlayStop.Text = "재생"; // 버튼 텍스트 업데이트
            }
            else
            {
                _mp.Play(); // 비디오 재생
                lblState.Text = "재생 중"; // 상태 레이블 업데이트
                btnVideoPlayStop.Text = "일시 정지"; // 버튼 텍스트 업데이트
            }
        }

        private void MainForm_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space && !urlTextBox.Focused) // 텍스트 입력 중이 아닐 때 Space 키로 토글
            {
                TogglePlayPause(); // 재생/정지 토글
                e.Handled = true; // 이벤트가 처리되었음을 표시
                e.SuppressKeyPress = true;
            }
        }

        private void urlTextBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                string enteredPath = urlTextBox.Text.Trim(); // 입력된 경로 가져오기

                if (File.Exists(enteredPath))
                {
                    PlayVideo(enteredPath); // 비디오 재생
                }
                else
                {
                    MessageBox.Show("유효한 미디어 파일 경로가 아닙니다.", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void btnClear_Click(object sender, EventArgs e)
        {
            // 비디오를 정지하고 클리어하는 과정
            if (_mp != null)
            {
                _mp.Stop(); // 비디오 정지
                _mp.Media = null; // MediaPlayer의 미디어를 클리어
            }

            // UI 요소 초기화
            isVideoLoaded = false;
            videoPath = null;
            mediaTrackBar.Value = 0; // TrackBar 초기화
            mediaTrackBar.Maximum = 100;
            totalDurationLabel.Text = "00:00:00"; // 총 비디오 시간 초기화
            currentTimeLabel.Text = "00:00:00"; // 현재 시간 초기화
            urlTextBox.Clear(); // 비디오 경로 텍스트 박스 초기화
            lblState.Text = "정지"; // 상태 레이블 초기화
            btnVideoPlayStop.Text = "재생";
        }

        private void 현재시간ToolStripMenuItem_MouseLeave(object sender, EventArgs e)
        {
            현재시간ToolStripMenuItem.Text = "현재시간"; // 원래의 텍스트로 되돌리기
        }

        private void 현재시간ToolStripMenuItem_Click(object sender, EventArgs e)
        {
            CurrentTimeForm currentTimeForm = new CurrentTimeForm();
            currentTimeForm.Show(); // 팝업 창 열기
        }

        private void 가져오기ToolStripMenuItem_Click(object sender, EventArgs e)
        {
            using (OpenFileDialog openFileDialog = new OpenFileDialog())
            {
                openFileDialog.InitialDirectory = "C:\\";
                openFileDialog.Filter = "MP4 Files (*.mp4)|*.mp4|All Files (*.*)|*.*";
                openFileDialog.Title = "비디오 파일 선택";

                if (openFileDialog.ShowDialog() == DialogResult.OK)
                {
                    PlayVideo(openFileDialog.FileName); // 선택한 비디오 재생
                }
            }
        }

        private void 새프로젝트ToolStripMenuItem_Click(object sender, EventArgs e)
        {
            // 새 MainForm 인스턴스 생성
            MainForm newMainForm = new MainForm(currentUser, loginForm); // 사용자 정보와 로그인 폼 전달

            // 새 MainForm 표시
            newMainForm.Show(); // 새로운 폼을 표시하여 독립적으로 동작하게 함
        }

        private async void 오디오로_내보내기ToolStripMenuItem_Click(object sender, EventArgs e)
        {
            // 비디오가 로드되지 않은 경우 경고 메시지 표시
            if (!isVideoLoaded)
            {
                MessageBox.Show("MP4 영상을 먼저 로드해야 합니다!", "경고", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return; // 메서드 종료
            }

            string sourcePath = urlTextBox.Text.Trim(); // 현재 비디오 경로 가져오기

            // 비디오 경로가 유효한지 확인
            if (string.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath))
            {
                MessageBox.Show("오디오로 저장할 유효한 영상 경로가 없습니다!", "경고", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return; // 메서드 종료
            }

            using (SaveFileDialog saveFileDialog = new SaveFileDialog())
            {
                saveFileDialog.Filter = "MP3 Files (*.mp3)|*.mp3";
                saveFileDialog.Title = "오디오 파일 저장";

                if (saveFileDialog.ShowDialog() == DialogResult.OK)
                {
                    string outputPath = saveFileDialog.FileName;
                    오디오로_내보내기ToolStripMenuItem.Enabled = false;
                    try
                    {
                        // 비디오에서 오디오 추출 및 MP3로 비동기 변환
                        await ExtractAudioAsync(sourcePath, outputPath);
                    }
                    finally
                    {
                        오디오로_내보내기ToolStripMenuItem.Enabled = true;
                    }
                }
            }
        }

        private async Task ExtractAudioAsync(string sourcePath, string outputPath)
        {
            var result = await _ffmpegRunner.ExtractAudioAsync(sourcePath, outputPath);
            MessageBox.Show(
                result.Message,
                result.Success ? "완료" : "오류",
                MessageBoxButtons.OK,
                result.Success ? MessageBoxIcon.Information : MessageBoxIcon.Error);
        }

        private void urlTextBox_Click(object sender, EventArgs e)
        {
            urlTextBox.SelectAll(); // 클릭 시 모든 텍스트 선택
        }

        private void 닫기ToolStripMenuItem_Click(object sender, EventArgs e)
        {
            // 현재 폼 닫기 (자원 해제 및 마지막 창일 때 LoginForm 종료는 FormClosing에서 처리)
            this.Close();
        }

        private void mediaTrackBar_Scroll(object sender, ScrollEventArgs e)
        {
            // TrackBar의 값에 따라 비디오 재생 위치 조정
            if (_mp != null)
            {
                currentTime = mediaTrackBar.Value; // TrackBar 현재 값을 double로 저장
                _mp.Time = (long)(currentTime * 1000); // MediaPlayer의 재생 위치를 밀리초로 설정
            }
        }

        private void MainForm_FormClosed(object sender, FormClosedEventArgs e)
        {
            // 폼이 닫힐 때 수행할 작업
            Console.WriteLine("MainForm이 종료되었습니다.");
        }
    }
}

