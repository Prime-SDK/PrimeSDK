using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using PrimeGames.SDK.Common;
using ViverseSDK;
using Logger = PrimeGames.SDK.Common.Logger;

namespace PrimeGames.SDK.Viverse {
    [UnityEngine.Scripting.Preserve]
    public sealed class ViverseAchievements : CommonAchievements {
        private readonly ViverseContext context;
        private readonly LeaderboardClient boards;
        private readonly AchievementsClient achievements;
        [UnityEngine.Scripting.Preserve]
        public ViverseAchievements(PreferencesReader preferences) {
            context = ViverseContext.Get(preferences);
            boards = new LeaderboardClient(context.Settings.appId);
            achievements = new AchievementsClient(context.Settings.appId);
            SetInitialized();
        }
        protected override void HappyTimeImpl() { }
        protected override async void UnlockImpl(string id) {
            try {
                await context.AuthReady;
                if (!context.SessionValid) throw new InvalidOperationException("Sign in before unlocking achievements");
                var payload = MiniJson.Serialize(new[] { new Dictionary<string, object> { ["api_name"] = id, ["unlock"] = true } });
                var result = await ViverseContext.Within(achievements.UnlockAchievements(payload, context.Token), "Viverse unlock");
                if (!result.success) throw new InvalidOperationException(result.error);
            } catch (Exception error) { Logger.CreateWarning("Viverse achievement", error.Message); }
        }
        protected override async void SetScoreImpl(string boardId, int score) {
            try {
                await context.AuthReady;
                if (!context.SessionValid) throw new InvalidOperationException("Sign in before submitting scores");
                var result = await ViverseContext.Within(boards.SubmitScore(boardId, score.ToString(CultureInfo.InvariantCulture), context.Token), "Viverse submit score");
                if (!result.success) throw new InvalidOperationException(result.error);
            } catch (Exception error) { Logger.CreateWarning("Viverse score", error.Message); }
        }
        protected override async void GetScoreImpl(string boardId, Action<int> callback) {
            int score = 0;
            try {
                await context.AuthReady;
                if (context.SessionValid) {
                    var result = await ViverseContext.Within(boards.GetLeaderboard(boardId, context.Token, aroundUser: true), "Viverse own score");
                    if (!result.success) throw new InvalidOperationException(result.error);
                    foreach (var row in Rows(result.data)) {
                        if (Text(row, "account_id", "user_id", "uid") == context.AccountId) { score = Number(row, "value", "score"); break; }
                    }
                }
            } catch (Exception error) { Logger.CreateWarning("Viverse own score", error.Message); }
            callback?.Invoke(score);
        }
        protected override async void GetLeaderboardImpl(string boardId, Action<Leaderboard> callback) {
            var board = new Leaderboard();
            try {
                await context.AuthReady;
                var task = context.SessionValid ? boards.GetLeaderboard(boardId, context.Token) : boards.GetGuestLeaderboard(boardId);
                var result = await ViverseContext.Within(task, "Viverse leaderboard");
                if (!result.success) throw new InvalidOperationException(result.error);
                board.players = Rows(result.data).Select(row => new PlayerScore {
                    displayName = Text(row, "display_name", "displayName", "name"),
                    position = Number(row, "rank", "position"), score = Number(row, "value", "score"),
                    profilePictureUrl = Text(row, "avatar_url", "profilePictureUrl")
                }).ToArray();
            } catch (Exception error) { Logger.CreateWarning("Viverse leaderboard", error.Message); }
            callback?.Invoke(board);
        }
        private static IEnumerable<Dictionary<string, object>> Rows(string json) {
            var root = ViverseJson.ParseObject(json);
            if (root.TryGetValue("data", out var data) && data is Dictionary<string, object> nested) root = nested;
            if (!root.TryGetValue("ranking", out var ranking) || ranking is not List<object> rows)
                throw new FormatException("Viverse leaderboard has no ranking array");
            return rows.OfType<Dictionary<string, object>>();
        }
        private static string Text(Dictionary<string, object> row, params string[] keys) {
            foreach (var key in keys) if (row.TryGetValue(key, out var value) && value != null) return Convert.ToString(value, CultureInfo.InvariantCulture);
            return "";
        }
        private static int Number(Dictionary<string, object> row, params string[] keys) {
            string text = Text(row, keys);
            if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number))
                throw new FormatException("Viverse leaderboard score/rank is outside integer range");
            return number;
        }
    }
}
