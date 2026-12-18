using MetroFramework.Forms;
using System;
using System.Threading;
using System.Windows.Forms;
using VisualVideoEditor_Project.Exceptions;

namespace VisualVideoEditor_Project.VideoEditor.Forms
{
    public partial class CurrentTimeForm : MetroForm
    {
        private Thread _timeThread; // 시간 업데이트를 위한 스레드
        private volatile bool _running; // 스레드 실행 여부

        public CurrentTimeForm()
        {
            InitializeComponents(); // UI 구성 요소 초기화
            this.FormClosing += CurrentTimeForm_FormClosing;
            _running = true; // 스레드 실행 플래그 초기화
            _timeThread = new Thread(UpdateTime); // 시간 업데이트 스레드 생성
            _timeThread.IsBackground = true; // 백그라운드 스레드로 설정
            _timeThread.Start(); // 스레드 시작
        }

        private void CurrentTimeForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            _running = false; // 폼 종료 시 백그라운드 스레드 중지
        }

        private void UpdateTime()
        {
            try
            {
                while (_running) // 스레드가 실행 중일 때 반복
                {
                    if (IsDisposed || !IsHandleCreated)
                    {
                        Thread.Sleep(200);
                        continue;
                    }

                    // BeginInvoke를 사용해 종료 시 데드락 방지
                    if (lblCurrentTime.InvokeRequired)
                    {
                        lblCurrentTime.BeginInvoke(new Action(UpdateCurrentTime));
                    }
                    else
                    {
                        UpdateCurrentTime();
                    }
                    Thread.Sleep(1000); // 1초 대기
                }
            }
            catch (ObjectDisposedException)
            {
                // 폼이 닫히는 중 발생하는 예외는 무시
            }
            catch (InvalidOperationException)
            {
                // 컨트롤 핸들이 해제된 경우 무시
            }
            catch (ThreadAbortException)
            {
                ResetUI();
            }
        }

        // UI 초기화 메서드
        private void ResetUI()
        {
            if (IsDisposed || !IsHandleCreated) return;
            if (lblCurrentTime.InvokeRequired)
            {
                lblCurrentTime.BeginInvoke(new Action(ResetUI));
            }
            else
            {
                lblCurrentTime.Text = "00:00:00";
            }
        }

        private void UpdateCurrentTime()
        {
            if (IsDisposed) return;
            lblCurrentTime.Text = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"); // 현재 시간 표시
        }

        private void btnStopTimeUpdate_Click(object sender, EventArgs e)
        {
            _running = false; // 시간 업데이트 중지
            if (_timeThread != null && _timeThread.IsAlive)
            {
                _timeThread.Join(1500); // 타임아웃을 두고 종료 대기
            }
            MessageBox.Show("시간 업데이트가 중지되었습니다.");
        }

        private void btnStartTimeUpdate_Click(object sender, EventArgs e)
        {
            if (!_running)
            {
                _running = true; // 시간 업데이트 재개
                _timeThread = new Thread(UpdateTime); // 새로운 스레드 생성
                _timeThread.IsBackground = true;
                _timeThread.Start(); // 스레드 시작
                MessageBox.Show("시간 업데이트가 시작되었습니다.");
            }
            else
            {
                MessageBox.Show("이미 시간 업데이트가 진행 중입니다.");
            }
        }
    }
}
