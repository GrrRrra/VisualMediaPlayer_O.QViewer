using System;
using System.Windows.Forms;
using MetroFramework.Forms;
using VisualVideoEditor_Project.VideoEditor.Account;

namespace VisualVideoEditor_Project
{
    public partial class LoginForm : MetroForm
    {
        private UserInfo userInfo; // UserInfo 인스턴스 추가

        public LoginForm()
        {
            InitializeComponent();
            userInfo = new UserInfo(); // UserInfo 인스턴스 초기화
            userInfo.LoadUserInfo(); // 사용자 정보 로드
        }

        private void metroButtonLogin_Click(object sender, EventArgs e)
        {
            string userId = metroTextBoxId.Text.Trim(); // 아이디 입력 필드
            string password = metroTextBoxPassword.Text; // 패스워드 입력 필드

            // OQCore 공통 인증 서비스로 다중 계정 및 SHA-256 해시 검증
            var auth = userInfo.Authenticate(userId, password);
            if (auth.Success && auth.Account != null)
            {
                AccountUser loggedInUser = new AccountUser
                {
                    Username = auth.Account.Username,
                    UserId = auth.Account.UserId,
                    Password = string.Empty
                };

                MessageBox.Show($"환영합니다, {loggedInUser.Username}님!", "로그인 성공", MessageBoxButtons.OK, MessageBoxIcon.Information);

                MainForm mainForm = new MainForm(loggedInUser, this);
                mainForm.Show();
                this.Hide();
            }
            else
            {
                MessageBox.Show(auth.Message, "로그인 실패", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void metroButtonCreateAccount_Click(object sender, EventArgs e)
        {
            // CreateAccount 폼을 로그인 폼 인스턴스를 인자로 전달하여 생성
            CreateAccount createAccountForm = new CreateAccount(this);
            createAccountForm.Show(); // 회원가입 폼을 표시
            this.Hide(); // 로그인 폼 숨기기 
        }
    }
}
