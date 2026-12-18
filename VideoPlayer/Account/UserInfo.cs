using System;
using System.Collections.Generic;
using System.IO;
using VisualVideoEditor_Project.VideoEditor.Account;

namespace VisualVideoEditor_Project
{
    public class UserInfo : IUserInfo, IFavoriteInfo
    {
        public string Username { get; set; }
        public string UserId { get; set; }
        public string Password { get; set; }

        public DateTime LastAccessDate { get; set; }
        public List<string> Favorites { get; set; }

        private const string FavoritesFilePath = "favorites.txt"; // 즐겨찾기 파일 경로

        public UserInfo()
        {
            Favorites = new List<string>(); // 즐겨찾기 리스트 초기화
        }

        public void LoadUserInfo()
        {
            // Properties.Settings에서 사용자 정보 로드
            Username = Properties.Settings.Default.Username;
            UserId = Properties.Settings.Default.UserId;
            Password = Properties.Settings.Default.Password;
            LastAccessDate = Properties.Settings.Default.LastAccessDate;
        }

        public bool IsUserExists(string username, string userId)
        {
            // 현재 설정된 사용자 정보와 비교
            return !string.IsNullOrEmpty(UserId) && (Username == username || UserId == userId);
        }

        public void Save()
        {
            // Properties.Settings에 사용자 정보 저장
            Properties.Settings.Default.Username = Username;
            Properties.Settings.Default.UserId = UserId;
            Properties.Settings.Default.Password = Password;
            Properties.Settings.Default.LastAccessDate = DateTime.Now;
            Properties.Settings.Default.Save(); // 설정 저장
        }

        public void Reset()
        {
            // 사용자 정보를 초기화
            Username = string.Empty;
            UserId = string.Empty;
            Password = string.Empty;
            Properties.Settings.Default.Username = string.Empty;
            Properties.Settings.Default.UserId = string.Empty;
            Properties.Settings.Default.Password = string.Empty;
            Properties.Settings.Default.Save();
            ResetFavorites(); // 즐겨찾기도 초기화
        }

        private void ResetFavorites()
        {
            if (File.Exists(FavoritesFilePath))
            {
                File.Delete(FavoritesFilePath);
            }
            Favorites.Clear(); // 즐겨찾기 리스트 초기화
        }

        public void LoadFavorites()
        {
            if (File.Exists(FavoritesFilePath))
            {
                Favorites.Clear(); // 기존 리스트 초기화
                var lines = File.ReadAllLines(FavoritesFilePath);
                foreach (var line in lines)
                {
                    Favorites.Add(line); // 파일에서 읽은 즐겨찾기를 추가
                }
            }
        }

        public void SaveFavorites()
        {
            using (StreamWriter writer = new StreamWriter(FavoritesFilePath, false))
            {
                foreach (var favorite in Favorites)
                {
                    writer.WriteLine(favorite); // 즐겨찾기 항목을 한 줄씩 파일에 기록
                }
            }
        }
    }
}
