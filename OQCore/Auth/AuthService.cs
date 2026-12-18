using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;

namespace OQCore.Auth;

[DataContract]
public sealed class AccountRecord
{
    [DataMember] public string UserId { get; set; } = string.Empty;
    [DataMember] public string Username { get; set; } = string.Empty;
    [DataMember] public string PasswordHash { get; set; } = string.Empty;
    [DataMember] public string LastAccessIso { get; set; } = string.Empty;
    [DataMember] public bool IsGuest { get; set; }

    public static AccountRecord CreateGuest() => new()
    {
        UserId = "guest",
        Username = "Guest",
        IsGuest = true,
        LastAccessIso = DateTime.Now.ToString("O")
    };
}

public sealed class AuthService
{
    private readonly string _filePath;

    public AuthService(string? filePath = null)
    {
        _filePath = string.IsNullOrWhiteSpace(filePath) ? OqStoragePaths.AccountsFilePath : filePath!;
        EnsureDefaultAccount();
    }

    public List<AccountRecord> LoadAll()
    {
        try
        {
            if (!File.Exists(_filePath))
                return new List<AccountRecord>();

            using var stream = File.OpenRead(_filePath);
            var serializer = new DataContractJsonSerializer(typeof(List<AccountRecord>));
            return serializer.ReadObject(stream) as List<AccountRecord> ?? new List<AccountRecord>();
        }
        catch
        {
            return new List<AccountRecord>();
        }
    }

    public (bool Success, string Message, AccountRecord? Account) Login(string userId, string password)
    {
        userId = (userId ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(userId) || string.IsNullOrEmpty(password))
            return (false, "아이디와 패스워드를 모두 입력해 주세요.", null);

        var accounts = LoadAll();
        string hash = HashPassword(password);
        var match = accounts.FirstOrDefault(a =>
            string.Equals(a.UserId, userId, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(a.PasswordHash, hash, StringComparison.Ordinal));

        if (match == null)
            return (false, "아이디 또는 패스워드가 올바르지 않습니다.", null);

        match.LastAccessIso = DateTime.Now.ToString("O");
        SaveAll(accounts);
        return (true, "로그인 성공", match);
    }

    public (bool Success, string Message, AccountRecord? Account) Register(string username, string userId, string password)
    {
        username = (username ?? string.Empty).Trim();
        userId = (userId ?? string.Empty).Trim();

        if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(userId) || string.IsNullOrEmpty(password))
            return (false, "모든 항목을 입력해 주세요.", null);

        var accounts = LoadAll();
        if (accounts.Any(a => string.Equals(a.UserId, userId, StringComparison.OrdinalIgnoreCase)))
            return (false, "이미 사용 중인 아이디입니다.", null);

        var created = new AccountRecord
        {
            Username = username,
            UserId = userId,
            PasswordHash = HashPassword(password),
            LastAccessIso = DateTime.Now.ToString("O"),
            IsGuest = false
        };

        accounts.Add(created);
        SaveAll(accounts);
        return (true, "회원가입이 완료되었습니다.", created);
    }

    public bool Exists(string userId)
    {
        userId = (userId ?? string.Empty).Trim();
        return LoadAll().Any(a => string.Equals(a.UserId, userId, StringComparison.OrdinalIgnoreCase));
    }

    public void ResetAll()
    {
        if (File.Exists(_filePath))
            File.Delete(_filePath);
        EnsureDefaultAccount();
    }

    private void EnsureDefaultAccount()
    {
        var accounts = LoadAll();
        if (accounts.Count == 0)
        {
            accounts.Add(new AccountRecord
            {
                UserId = "admin",
                Username = "O.Q Studio",
                PasswordHash = HashPassword("1234"),
                LastAccessIso = DateTime.Now.ToString("O")
            });
            SaveAll(accounts);
        }
    }

    private void SaveAll(List<AccountRecord> accounts)
    {
        string? dir = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        using var stream = File.Create(_filePath);
        var serializer = new DataContractJsonSerializer(typeof(List<AccountRecord>));
        serializer.WriteObject(stream, accounts);
    }

    public static string HashPassword(string plain)
    {
        using var sha = SHA256.Create();
        byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes("OQStudio::" + plain));
        var sb = new StringBuilder(bytes.Length * 2);
        foreach (byte b in bytes)
            sb.Append(b.ToString("x2"));
        return sb.ToString();
    }
}
