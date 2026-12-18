using System;
using System.Collections.Generic;
using System.Linq;
using OQCore.Auth;
using OQCore.Media;
using VisualVideoEditor_Project.VideoEditor.Account;

namespace VisualVideoEditor_Project
{
    public class UserInfo : IUserInfo, IFavoriteInfo
    {
        private readonly AuthService _authService = new AuthService();
        private readonly SharedMediaStore _mediaStore = new SharedMediaStore();

        public string Username { get; set; }
        public string UserId { get; set; }
        public string Password { get; set; }

        public DateTime LastAccessDate { get; set; }
        public List<string> Favorites { get; set; }

        public UserInfo()
        {
            Favorites = new List<string>();
        }

        public void LoadUserInfo()
        {
            var first = _authService.LoadAll().FirstOrDefault();
            if (first != null)
            {
                Username = first.Username;
                UserId = first.UserId;
                Password = string.Empty;
            }
        }

        public (bool Success, string Message, AccountRecord Account) Authenticate(string userId, string password)
        {
            var result = _authService.Login(userId, password);
            if (result.Success && result.Account != null)
            {
                Username = result.Account.Username;
                UserId = result.Account.UserId;
                LastAccessDate = DateTime.Now;
            }
            return result;
        }

        public (bool Success, string Message, AccountRecord Account) RegisterAccount(string username, string userId, string password)
        {
            return _authService.Register(username, userId, password);
        }

        public bool IsUserExists(string username, string userId)
        {
            return _authService.Exists(userId);
        }

        public void Save()
        {
            _authService.Register(Username, UserId, Password);
        }

        public void Reset()
        {
            Username = string.Empty;
            UserId = string.Empty;
            Password = string.Empty;
            _authService.ResetAll();
            Favorites.Clear();
        }

        public void LoadFavorites()
        {
            Favorites.Clear();
            foreach (var item in _mediaStore.LoadAll())
            {
                if (item.IsFavorite && !string.IsNullOrWhiteSpace(item.FilePath))
                {
                    Favorites.Add($"{item.Name},{item.FilePath}");
                }
            }
        }

        public void SaveFavorites()
        {
            var existing = _mediaStore.LoadAll();
            var keepNonFavorites = existing.Where(x => !x.IsFavorite).ToList();

            foreach (var fav in Favorites)
            {
                var parts = fav.Split(new[] { ',' }, 2);
                if (parts.Length != 2) continue;

                string name = parts[0].Trim();
                string path = parts[1].Trim();
                var match = keepNonFavorites.FirstOrDefault(x =>
                    string.Equals(x.FilePath, path, StringComparison.OrdinalIgnoreCase));

                if (match != null)
                {
                    match.Name = name;
                    match.IsFavorite = true;
                }
                else
                {
                    keepNonFavorites.Add(new SharedMediaEntry
                    {
                        Name = name,
                        FilePath = path,
                        Kind = "Video",
                        IsFavorite = true,
                        OwnerUserId = UserId ?? string.Empty
                    });
                }
            }

            _mediaStore.SaveAll(keepNonFavorites);
        }
    }
}
