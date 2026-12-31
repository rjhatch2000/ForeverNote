using ForeverNote.Core.Data;
using ForeverNote.Core.Domain.Users;
using ForeverNote.Services.Users;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace ForeverNote.Services.Authentication
{
    public class ApiKeyService : IApiKeyService
    {
        // Shows what it is when someone finds it in a file
        private const string PREFIX = "fn_";
        private const string CHARACTERS = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";
        private const int LENGTH = 43;

        private readonly IRepository<ApiKey> _apiKeyRepository;
        private readonly IUserService _userService;

        public ApiKeyService(IRepository<ApiKey> apiKeyRepository, IUserService userService)
        {
            _apiKeyRepository = apiKeyRepository;
            _userService = userService;
        }

        public IList<ApiKey> GetKeys(string userId)
        {
            return _apiKeyRepository.Table.Where(x => x.UserId == userId).OrderByDescending(x => x.CreatedOnUtc).ToList();
        }

        public async Task<string> Create(string userId, string name, bool hasFullAccess, bool canSeeAlerts)
        {
            var key = PREFIX + RandomNumberGenerator.GetString(CHARACTERS, LENGTH);
            _ = await _apiKeyRepository.InsertAsync(new ApiKey
            {
                Name = name,
                KeyHash = GetHash(key),
                UserId = userId,
                HasFullAccess = hasFullAccess,
                CanSeeAlerts = canSeeAlerts,
            });
            return key;
        }

        public async Task<(ApiKey Key, User User)?> Use(string key)
        {
            if (string.IsNullOrEmpty(key) || !key.StartsWith(PREFIX, StringComparison.Ordinal))
                return null;

            var hash = GetHash(key);
            var apiKey = _apiKeyRepository.Table.FirstOrDefault(x => x.KeyHash == hash);
            if (apiKey == null)
                return null;
            var user = await _userService.GetUserById(apiKey.UserId);
            if (user is not { Active: true, Deleted: false })
                return null;

            // Not for every request: a program can send many
            var now = DateTime.UtcNow;
            if (apiKey.LastUsedOnUtc == null || now - apiKey.LastUsedOnUtc > TimeSpan.FromMinutes(1))
                await _apiKeyRepository.UpdateField(apiKey.Id, x => x.LastUsedOnUtc, now);
            await _userService.UpdateLastActivity(user);

            return (apiKey, user);
        }

        public async Task SetCanSeeAlerts(string userId, string id, bool canSeeAlerts)
        {
            if (_apiKeyRepository.Table.Any(x => x.Id == id && x.UserId == userId))
                await _apiKeyRepository.UpdateField(id, x => x.CanSeeAlerts, canSeeAlerts);
        }

        public Task Delete(string userId, string id)
        {
            return _apiKeyRepository.DeleteManyAsync(x => x.Id == id && x.UserId == userId);
        }

        // Not slow like the hash of a password: nobody can guess a key of this length
        private static string GetHash(string key) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
    }
}
