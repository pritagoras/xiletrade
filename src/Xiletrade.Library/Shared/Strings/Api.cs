namespace Xiletrade.Library.Shared;

public static partial class Strings
{
    internal static class Api
    {
        internal const string League = "https://api.pathofexile.com/league?realm=pc?type=main";

        internal static string NinjaLeague { get => GetNinjaLeague(IsPoe2); }
        internal static string NinjaItem { get => GetNinjaItem(IsPoe2); }
        internal static string NinjaExchangeOverview { get => GetNinjaExchangeOverview(IsPoe2); }
        internal static string NinjaExchangeDetails { get => GetNinjaExchangeDetails(IsPoe2); }
        internal static string CurrencyExchange { get => GetCurrencyExchange(IsPoe2); }

        internal static string Trade { get => GetTrade(Gateway, IsPoe2); }
        internal static string Fetch { get => GetFetch(Gateway, IsPoe2); }
        internal static string Exchange { get => GetExchange(Gateway, IsPoe2); }
        internal static string Whisper { get => GetWhisper(Gateway, IsPoe2); }

        // Explicit game/gateway selectors keep route selection testable without mutating global game state.
        internal static string GetNinjaLeague(bool poe2) => poe2 ? _ninjaLeague2 : _ninjaLeague1;
        internal static string GetNinjaItem(bool poe2) => poe2 ? _ninjaItem2 : _ninjaItem1;
        internal static string GetNinjaExchangeOverview(bool poe2) => poe2 ? _ninjaExchangeOverview2 : _ninjaExchangeOverview1;
        internal static string GetNinjaExchangeDetails(bool poe2) => poe2 ? _ninjaExchangeDetails2 : _ninjaExchangeDetails1;
        internal static string GetCurrencyExchange(bool poe2) => poe2 ? _currencyExchange2 : _currencyExchange1;
        internal static string GetTrade(int gateway, bool poe2) => (poe2 ? _trade2 : _trade1)[gateway];
        internal static string GetFetch(int gateway, bool poe2) => (poe2 ? _fetch2 : _fetch1)[gateway];
        internal static string GetExchange(int gateway, bool poe2) => (poe2 ? _exchange2 : _exchange1)[gateway];
        internal static string GetWhisper(int gateway, bool poe2) => (poe2 ? _whisper2 : _whisper1)[gateway];
        internal static string GetLive(int gateway, bool poe2)
            => string.Concat(GetTrade(gateway, poe2).Replace("https://", "wss://").Replace("/search/", "/live/"), poe2 ? "poe2/" : string.Empty);
        internal static string GetSearchPage(string league, string searchId, bool poe2, int gateway)
            => string.Concat(GetTrade(gateway, poe2).Replace("/api/", "/"), poe2 ? "poe2/" : string.Empty, league, "/", searchId);

        /// <summary>Page of a search on the trade site : trade/search/{league}/{id}, trade2/search/poe2/{league}/{id}.</summary>
        /// <remarks>Referer of the requests made from this page (hideout tokens are checked with it).</remarks>
        internal static string GetSearchPage(string league, string searchId)
            => GetSearchPage(league, searchId, IsPoe2, Gateway);

        /// <summary>Websocket of the live searches : same server as the search, the league and the search id are added.</summary>
        /// <remarks>Same paths as the trade site : api/trade/live/{league}/{id}, api/trade2/live/poe2/{league}/{id}.</remarks>
        internal static string Live => GetLive(Gateway, IsPoe2);

        internal static string GetUpdate(int idxLang) => GetUpdate(idxLang, IsPoe2);

        /// <summary>Trade data api of a language (and of its server), for the given game.</summary>
        internal static string GetUpdate(int idxLang, bool poe2) => poe2 ? _update2[idxLang] : _update1[idxLang];

        // private members
        private static readonly string[] _trade1 = ["https://www.pathofexile.com/api/trade/search/", "https://poe.kakaogames.com/api/trade/search/", "https://fr.pathofexile.com/api/trade/search/", "https://es.pathofexile.com/api/trade/search/", "https://de.pathofexile.com/api/trade/search/", "https://br.pathofexile.com/api/trade/search/", "https://ru.pathofexile.com/api/trade/search/", "https://th.pathofexile.com/api/trade/search/", "https://pathofexile.tw/api/trade/search/", "https://poe.game.qq.com/api/trade/search/", "https://jp.pathofexile.com/api/trade/search/"];
        private static readonly string[] _update1 = ["https://www.pathofexile.com/api/trade/data/", "https://poe.kakaogames.com/api/trade/data/", "https://fr.pathofexile.com/api/trade/data/", "https://es.pathofexile.com/api/trade/data/", "https://de.pathofexile.com/api/trade/data/", "https://br.pathofexile.com/api/trade/data/", "https://ru.pathofexile.com/api/trade/data/", "https://th.pathofexile.com/api/trade/data/", "https://pathofexile.tw/api/trade/data/", "https://poe.game.qq.com/api/trade/data/", "https://jp.pathofexile.com/api/trade/data/"];
        private static readonly string[] _fetch1 = ["https://www.pathofexile.com/api/trade/fetch/", "https://poe.kakaogames.com/api/trade/fetch/", "https://fr.pathofexile.com/api/trade/fetch/", "https://es.pathofexile.com/api/trade/fetch/", "https://de.pathofexile.com/api/trade/fetch/", "https://br.pathofexile.com/api/trade/fetch/", "https://ru.pathofexile.com/api/trade/fetch/", "https://th.pathofexile.com/api/trade/fetch/", "https://pathofexile.tw/api/trade/fetch/", "https://poe.game.qq.com/api/trade/fetch/", "https://jp.pathofexile.com/api/trade/fetch/"];
        private static readonly string[] _exchange1 = ["https://www.pathofexile.com/api/trade/exchange/", "https://poe.kakaogames.com/api/trade/exchange/", "https://fr.pathofexile.com/api/trade/exchange/", "https://es.pathofexile.com/api/trade/exchange/", "https://de.pathofexile.com/api/trade/exchange/", "https://br.pathofexile.com/api/trade/exchange/", "https://ru.pathofexile.com/api/trade/exchange/", "https://th.pathofexile.com/api/trade/exchange/", "https://pathofexile.tw/api/trade/exchange/", "https://poe.game.qq.com/api/trade/exchange/", "https://jp.pathofexile.com/api/trade/exchange/"];
        private static readonly string[] _whisper1 = ["https://www.pathofexile.com/api/trade/whisper", "https://poe.kakaogames.com/api/trade/whisper", "https://fr.pathofexile.com/api/trade/whisper", "https://es.pathofexile.com/api/trade/whisper", "https://de.pathofexile.com/api/trade/whisper", "https://br.pathofexile.com/api/trade/whisper", "https://ru.pathofexile.com/api/trade/whisper", "https://th.pathofexile.com/api/trade/whisper", "https://pathofexile.tw/api/trade/whisper", "https://poe.game.qq.com/api/trade/whisper", "https://jp.pathofexile.com/api/trade/whisper"];
        private static readonly string _ninjaLeague1 = "https://poe.ninja/poe1/api/data/index-state";
        private static readonly string _ninjaItem1 = "https://poe.ninja/poe1/api/economy/stash/current/item/overview?league=";
        private static readonly string _ninjaExchangeOverview1 = "https://poe.ninja/poe1/api/economy/exchange/current/overview?league=";
        private static readonly string _ninjaExchangeDetails1 = "https://poe.ninja/poe1/api/economy/exchange/current/details?league=";
        private static readonly string _currencyExchange1 = "https://api.pathofexile.com/currency-exchange";
        //private static readonly string _currencyExchangeCdn1 = "https://web.poecdn.com/api/currency-exchange";

        private static readonly string[] _trade2 = ["https://www.pathofexile.com/api/trade2/search/", "https://poe.kakaogames.com/api/trade2/search/", "https://fr.pathofexile.com/api/trade2/search/", "https://es.pathofexile.com/api/trade2/search/", "https://de.pathofexile.com/api/trade2/search/", "https://br.pathofexile.com/api/trade2/search/", "https://ru.pathofexile.com/api/trade2/search/", "https://th.pathofexile.com/api/trade2/search/", "https://pathofexile.tw/api/trade2/search/", "https://poe.game.qq.com/api/trade2/search/", "https://jp.pathofexile.com/api/trade2/search/"];
        private static readonly string[] _update2 = ["https://www.pathofexile.com/api/trade2/data/", "https://poe.kakaogames.com/api/trade2/data/", "https://fr.pathofexile.com/api/trade2/data/", "https://es.pathofexile.com/api/trade2/data/", "https://de.pathofexile.com/api/trade2/data/", "https://br.pathofexile.com/api/trade2/data/", "https://ru.pathofexile.com/api/trade2/data/", "https://th.pathofexile.com/api/trade2/data/", "https://pathofexile.tw/api/trade2/data/", "https://poe.game.qq.com/api/trade2/data/", "https://jp.pathofexile.com/api/trade2/data/"];
        private static readonly string[] _fetch2 = ["https://www.pathofexile.com/api/trade2/fetch/", "https://poe.kakaogames.com/api/trade2/fetch/", "https://fr.pathofexile.com/api/trade2/fetch/", "https://es.pathofexile.com/api/trade2/fetch/", "https://de.pathofexile.com/api/trade2/fetch/", "https://br.pathofexile.com/api/trade2/fetch/", "https://ru.pathofexile.com/api/trade2/fetch/", "https://th.pathofexile.com/api/trade2/fetch/", "https://pathofexile.tw/api/trade2/fetch/", "https://poe.game.qq.com/api/trade2/fetch/", "https://jp.pathofexile.com/api/trade2/fetch/"];
        private static readonly string[] _exchange2 = ["https://www.pathofexile.com/api/trade2/exchange/", "https://poe.kakaogames.com/api/trade2/exchange/", "https://fr.pathofexile.com/api/trade2/exchange/", "https://es.pathofexile.com/api/trade2/exchange/", "https://de.pathofexile.com/api/trade2/exchange/", "https://br.pathofexile.com/api/trade2/exchange/", "https://ru.pathofexile.com/api/trade2/exchange/", "https://th.pathofexile.com/api/trade2/exchange/", "https://pathofexile.tw/api/trade2/exchange/", "https://poe.game.qq.com/api/trade2/exchange/", "https://jp.pathofexile.com/api/trade2/exchange/"];
        private static readonly string[] _whisper2 = ["https://www.pathofexile.com/api/trade2/whisper", "https://poe.kakaogames.com/api/trade2/whisper", "https://fr.pathofexile.com/api/trade2/whisper", "https://es.pathofexile.com/api/trade2/whisper", "https://de.pathofexile.com/api/trade2/whisper", "https://br.pathofexile.com/api/trade2/whisper", "https://ru.pathofexile.com/api/trade2/whisper", "https://th.pathofexile.com/api/trade2/whisper", "https://pathofexile.tw/api/trade2/whisper", "https://poe.game.qq.com/api/trade2/whisper", "https://jp.pathofexile.com/api/trade2/whisper"];
        private static readonly string _ninjaLeague2 = "https://poe.ninja/poe2/api/data/index-state";
        private static readonly string _ninjaItem2 = "https://poe.ninja/poe2/api/economy/stash/current/item/overview?league=";
        private static readonly string _ninjaExchangeOverview2 = "https://poe.ninja/poe2/api/economy/exchange/current/overview?league=";
        private static readonly string _ninjaExchangeDetails2 = "https://poe.ninja/poe2/api/economy/exchange/current/details?league=";
        private static readonly string _currencyExchange2 = "https://api.pathofexile.com/currency-exchange/poe2";
        //private static readonly string _currencyExchangeCdn2 = "https://web.poecdn.com/api/currency-exchange/poe2";
    }
}
