using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xiletrade.Library.Models.Application.Configuration.DTO;
using Xiletrade.Library.Models.Application.LiveSearch;
using Xiletrade.Library.Models.Application.Notification;
using Xiletrade.Library.Models.Poe.Contract;
using Xiletrade.Library.Models.Poe.Domain;
using Xiletrade.Library.Services.Interface;
using Xiletrade.Library.Shared;
using Xiletrade.Library.Shared.Enum;
using Xiletrade.Library.ViewModels.Live;
using Xiletrade.Library.ViewModels.Main.Result;

namespace Xiletrade.Library.Services;

/// <summary>
/// Live searches of the trade site : the new listings are fetched and displayed in toasts,
/// the last <see cref="MaxHistory"/> of each live search are listed in its tab.
/// </summary>
/// <remarks>
/// The fetches are limited for all the live searches together : at most one every <see cref="FetchInterval"/>,
/// none during a fetch, and none when a window of the fetch limits of the api would go over <see cref="MaxFetchUsage"/>
/// of its maximum (the rest is kept for the price checks, see <see cref="PoeApiService"/>). Only the newest live result of each
/// live search waits for a fetch, while its token is valid, and the live searches take turns (see <see cref="LiveFetchQueue{TKey}"/>).
/// Up to <see cref="MaxSessions"/> live searches together, each one numbered (its toasts show its number) and paused
/// or stopped alone, or all together (overlay). They share the limits above : more live results, not more requests.
/// The connections and requests are made by the net service (session cookie, rate limits). Each change of the
/// live searches is sent as a <see cref="LiveSearchStateMessage"/> (weak messenger) to the view models which display it.
/// The steps are logged in debug only (no code in release).
/// </remarks>
public sealed class LiveSearchService : IDisposable
{
    /// <summary>Live searches at the same time.</summary>
    internal const int MaxSessions = 12;

    /// <summary>Live results kept by live search, listed in its tab.</summary>
    internal const int MaxHistory = 100;

    private const int MaxToasts = 6;
    private const int MaxPinned = 3;
    private const int MaxResultsPerMinute = 60;
    private const int MaxSavedQueryBytes = 1024 * 1024;
    /// <summary>Part of each window of the fetch limits the live searches can use.</summary>
    internal const double MaxFetchUsage = 0.6;

    private static readonly TimeSpan FetchInterval = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan ToastDuration = TimeSpan.FromSeconds(30);
    /// <summary>A token is valid about 10 seconds.</summary>
    private static readonly TimeSpan TokenLifetime = TimeSpan.FromSeconds(8);
    /// <summary>Time between the first connections of two live searches.</summary>
    private static readonly TimeSpan ConnectInterval = TimeSpan.FromSeconds(2);

    private readonly ILogger<LiveSearchService> _logger;
    private readonly DataManagerService _dm;
    private readonly INetService _net;
    private readonly ITokenService _token;
    private readonly INotificationService _notif;

    private readonly Lock _gate = new();
    private readonly List<LiveSearchSession> _sessions = [];
    // ids of the toasts of the live searches displayed, oldest first (removed when they are closed or expire)
    private readonly Queue<string> _toasts = new();
    // ids of the pinned toasts, out of the toasts above
    private readonly HashSet<string> _pinned = new(StringComparer.Ordinal);
    private readonly LiveToastStateViewModel _toastState = new();

    // given to the toasts of the live results : created once
    private readonly Func<string, string, Task<bool>> _travelToHideout;
    private readonly Action<string> _dismissToast;
    private readonly Func<LiveItemViewModel, bool> _tryPin;

    // results waiting for a fetch, and the loop which fetches them (both under the lock of the queue)
    private readonly LiveFetchQueue<LiveSearchSession> _queue = new(TokenLifetime);
    private bool _pumping;
    // time (Now) from which a fetch may start, used by the loop only
    private TimeSpan _nextFetch;
    // time (Now) from which a new live search may connect (under the gate)
    private TimeSpan _nextConnect;

    private static TimeSpan Now => Stopwatch.GetElapsedTime(0);

    // all the live searches paused (overlay) : set again on each one, each one can be paused or resumed alone
    private volatile bool _isPaused;

    /// <summary>A live search is listening.</summary>
    internal bool IsRunning
    {
        get
        {
            lock (_gate)
            {
                return _sessions.Count > 0;
            }
        }
    }

    /// <summary>All the live searches paused (overlay) : their results are skipped, the connections are kept.</summary>
    internal bool IsPaused => _isPaused;

    public LiveSearchService(ILogger<LiveSearchService> logger, DataManagerService dm, INetService net,
        ITokenService token, INotificationService notif, PoeApiService poeApi)
    {
        _logger = logger;
        _dm = dm;
        _net = net;
        _token = token;
        _notif = notif;
        _travelToHideout = poeApi.TravelToHideoutAsync;
        _dismissToast = DismissToast;
        _tryPin = TryPin;

        // toasts closed or expired : out of the toasts, a pinned one frees its place
        _notif.NotificationRemoved += OnNotificationRemoved;
    }

    /// <summary>
    /// Starts a live search : the query is searched to get its id, then its new listings are listened to.
    /// </summary>
    /// <param name="query">Json of the search (same as the custom search).</param>
    /// <param name="label">Name of the preset or search text, null : "Live" and its number.</param>
    /// <param name="criteria">Criteria of the custom search, given back to the form.</param>
    /// <returns>False when it could not start (the reason is displayed).</returns>
    internal async Task<bool> StartAsync(byte[] query, string league, string label, LiveSearchCriteria criteria)
    {
        if (!CanStart(query))
        {
            return false;
        }

        // the session is sent by the net service : checked here to tell the user before searching
        if (!_token.TryGetToken(out var sessionId, useCustom: true) || !RegexUtil.MD5().IsMatch(sessionId))
        {
#if DEBUG
            _logger.LogDebug("Live search : no valid session cookie");
#endif
            Notify(Resources.Resources.Main298_LiveNoSession, NotificationStatus.Error);
            return false;
        }

        string searchId;
        try
        {
            var result = await _net.SendHTTPBytes(query, Strings.Api.Trade + league, Client.Trade).ConfigureAwait(false);
            searchId = result.Length > 0 ? _dm.Json.Deserialize<ResultData>(result)?.Id : null;
        }
        catch (Exception ex) // network, timeout, json, or any other error of the net service : never thrown to the command
        {
#if DEBUG
            _logger.LogDebug("Live search : search failed, {Exception} {Message}", ex.GetType().Name, ex.Message);
#endif
            Notify(Resources.Resources.Main299_LiveNotStarted + "\n" + ex.Message, NotificationStatus.Error);
            return false;
        }
        if (string.IsNullOrEmpty(searchId))
        {
#if DEBUG
            _logger.LogDebug("Live search : search without id");
#endif
            Notify(Resources.Resources.Main299_LiveNotStarted, NotificationStatus.Error);
            return false;
        }
        var details = GetSearchDetails(query);
        return Listen(query, searchId, league, string.IsNullOrWhiteSpace(label) ? GetSearchTitle(details) : label, criteria, details);
    }

    /// <summary>
    /// Starts the live search of a link of the trade site : the link already has the league and the id of the search.
    /// </summary>
    /// <param name="name">Name of its saved preset, null : title of the search.</param>
    public Task<bool> StartFromLinkAsync(string text, string name = null)
    {
        if (!TradeLink.TryParse(text, out var link))
        {
            Notify("Pegá un enlace de búsqueda de PoE 2 (pathofexile.com/trade2/search/... o pathofexile2.com/trade/search/...).", NotificationStatus.Warning);
            return Task.FromResult(false);
        }
        var poe2 = _dm.Config.Options.GameVersion is 1;
        if (link.IsPoe2 != poe2)
        {
            Notify(link.IsPoe2 ? "El link es de PoE 2 y Xiletrade está en PoE 1." : "El link es de PoE 1 y Xiletrade está en PoE 2.", NotificationStatus.Warning);
            return Task.FromResult(false);
        }
        if (!_token.TryGetToken(out var sessionId, useCustom: true) || !RegexUtil.MD5().IsMatch(sessionId))
        {
            Notify(Resources.Resources.Main298_LiveNoSession, NotificationStatus.Error);
            return Task.FromResult(false);
        }
        // no json of the search : the link identifies it (the same link is not started twice)
        var key = System.Text.Encoding.UTF8.GetBytes("link:" + link.League + "/" + link.Id);
        if (!CanStart(key))
        {
            return Task.FromResult(false);
        }
        var details = TradeLink.TryDecodeQuery(link.Id, out var query)
            ? GetSearchDetails(query)
            : LiveSearchDetails.Unavailable;
        var label = string.IsNullOrWhiteSpace(name) ? GetSearchTitle(details) ?? "Link " + link.League : name;
        return Task.FromResult(Listen(key, link.Id, link.League, label, null, details, text.Trim()));
    }

    /// <summary>Saves a running live search under a user supplied name.</summary>
    internal bool SavePreset(int number, string name)
    {
        name = name?.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            Notify("Escribí un nombre para guardar la búsqueda.", NotificationStatus.Warning);
            return false;
        }

        LiveSearchPreset preset;
        var tooLarge = false;
        lock (_gate)
        {
            var session = _sessions.FirstOrDefault(x => x.Number == number);
            if (session is null)
            {
                return false;
            }
            if (session.SourceLink is null && session.Query is not { Length: > 0 and <= MaxSavedQueryBytes })
            {
                tooLarge = true;
            }
            preset = tooLarge ? null : new()
            {
                Name = name,
                Poe2 = session.IsPoe2,
                League = session.League,
                Query = session.SourceLink is null ? [.. session.Query] : null,
                Link = session.SourceLink
            };
        }
        if (tooLarge)
        {
            Notify("La búsqueda es demasiado grande para guardarla.", NotificationStatus.Warning);
            return false;
        }

        var previous = _dm.SearchPreset.LiveSearch;
        _dm.SearchPreset.LiveSearch = [.. previous ?? [], preset];
        if (!_dm.SaveSearchPreset())
        {
            _dm.SearchPreset.LiveSearch = previous;
            return false;
        }

        // the live search takes the name at once
        lock (_gate)
        {
            foreach (var session in _sessions)
            {
                if (session.Number == number)
                {
                    session.Label = name;
                }
            }
        }
        SendState();

        WeakReferenceMessenger.Default.Send(new LiveSearchPresetsChangedMessage(_dm.SearchPreset.LiveSearch));
        Notify("Búsqueda guardada: " + name, NotificationStatus.Success);
        return true;
    }

    /// <summary>Saved live searches of both games.</summary>
    internal LiveSearchPreset[] GetSavedPresets() => _dm.SearchPreset.LiveSearch ?? [];

    /// <summary>Removes a saved live search and persists the configuration.</summary>
    internal bool DeletePreset(LiveSearchPreset preset)
    {
        var previous = _dm.SearchPreset.LiveSearch;
        if (previous is null || !previous.Any(x => ReferenceEquals(x, preset)))
        {
            return false;
        }
        var updated = previous.Where(x => !ReferenceEquals(x, preset)).ToArray();
        _dm.SearchPreset.LiveSearch = updated.Length > 0 ? updated : null;
        if (!_dm.SaveSearchPreset())
        {
            _dm.SearchPreset.LiveSearch = previous;
            return false;
        }
        WeakReferenceMessenger.Default.Send(new LiveSearchPresetsChangedMessage(_dm.SearchPreset.LiveSearch ?? []));
        return true;
    }

    /// <summary>
    /// Starts all saved searches for the current game, one at a time, only after an explicit user action.
    /// The delay avoids sending a burst of search-creation requests to the trade API.
    /// </summary>
    internal async Task<int> StartAllSavedPresetsAsync()
    {
        var isPoe2 = _dm.Config.Options.GameVersion is 1;
        var presets = GetSavedPresets().Where(x => x is not null && x.Poe2 == isPoe2).ToArray();
        var started = 0;
        var attempted = 0;
        foreach (var preset in presets)
        {
            lock (_gate)
            {
                if (_sessions.Count >= MaxSessions)
                {
                    break;
                }
            }

            if (attempted > 0)
            {
                await Task.Delay(TimeSpan.FromSeconds(3)).ConfigureAwait(false);
            }
            attempted++;

            if (await StartPresetAsync(preset).ConfigureAwait(false))
            {
                started++;
            }
        }

        Notify("Se iniciaron " + started + " de " + presets.Length + " búsquedas guardadas.", 
            started > 0 ? NotificationStatus.Success : NotificationStatus.Warning);
        return started;
    }

    /// <summary>Starts a previously saved search.</summary>
    internal Task<bool> StartPresetAsync(LiveSearchPreset preset)
    {
        var isPoe2 = _dm.Config.Options.GameVersion is 1;
        if (preset is null || preset.Poe2 != isPoe2)
        {
            Notify("Este preset pertenece a otro juego. Cambiá PoE 1 / PoE 2 para abrirlo.", NotificationStatus.Warning);
            return Task.FromResult(false);
        }
        if (!string.IsNullOrWhiteSpace(preset.Link))
        {
            return StartFromLinkAsync(preset.Link, preset.Name);
        }
        if (preset.Query is not { Length: > 0 })
        {
            Notify("El preset no contiene una búsqueda válida.", NotificationStatus.Warning);
            return Task.FromResult(false);
        }
        return StartAsync(preset.Query, preset.League, preset.Name, null);
    }

    private string GetSearchDetails(byte[] query)
        => LiveSearchDetails.Format(query, GetStatText, GetCategoryText);

    private static string GetSearchTitle(string details)
    {
        if (string.IsNullOrWhiteSpace(details) || details is LiveSearchDetails.Unavailable)
        {
            return null;
        }
        var end = details.IndexOf('\n');
        var title = (end < 0 ? details : details[..end]).Trim();
        return title is "Búsqueda" or "" ? null : title;
    }

    private string GetStatText(string id)
    {
        foreach (var filter in _dm.Filter?.Result ?? [])
        {
            foreach (var entry in filter.Entries ?? [])
            {
                if (entry.ID == id && !string.IsNullOrWhiteSpace(entry.Text))
                {
                    return entry.Text;
                }
            }
        }
        return null;
    }

    private string GetCategoryText(string id)
    {
        var label = _dm.Items?.FirstOrDefault(x => x.Id == id)?.Label;
        if (!string.IsNullOrEmpty(label))
        {
            return label;
        }
        var separator = id.LastIndexOf('.');
        if (separator > 0)
        {
            var parent = _dm.Items?.FirstOrDefault(x => x.Id == id[..separator])?.Label;
            var itemClass = _dm.ItemClasses?.FirstOrDefault(x => string.Equals(x.IdOrigin, id[(separator + 1)..], StringComparison.OrdinalIgnoreCase))?.Name;
            if (!string.IsNullOrEmpty(parent) && !string.IsNullOrEmpty(itemClass))
            {
                return parent + " · " + itemClass;
            }
        }
        return _dm.ItemClasses?.FirstOrDefault(x => x.IdOrigin == id)?.Name;
    }

    private bool Listen(byte[] query, string searchId, string league, string label, LiveSearchCriteria criteria, string details, string sourceLink = null)
    {
        LiveSearchSession session;
        lock (_gate)
        {
            // checked again : another form may have started one meanwhile
            if (_sessions.Count >= MaxSessions || IsStarted(query))
            {
                return false;
            }
            var number = GetFreeNumber();
            var now = Now;
            var connectAt = _nextConnect > now ? _nextConnect : now;
            _nextConnect = connectAt + ConnectInterval;
            session = new LiveSearchSession(_net, Strings.Api.Live + league + "/" + searchId, Strings.Api.Fetch,
                Strings.Api.GetSearchPage(league, searchId) + "/live", searchId,
                MaxResultsPerMinute, OnResult, OnAuthenticated, OnTooBroad, _logger)
            {
                Number = number,
                StartDelay = connectAt - now,
                Label = string.IsNullOrWhiteSpace(label) ? null : label,
                Query = query,
                League = league,
                IsPoe2 = _dm.Config.Options.GameVersion is 1,
                SourceLink = sourceLink,
                Criteria = criteria,
                SearchDetails = details
            };
            _sessions.Add(session);
        }
#if DEBUG
        _logger.LogDebug("Live search {Number} : search id {SearchId}, league {League}", session.Number, searchId, league);
#endif
        SendState();
        _ = RunAsync(session);
        return true;
    }

    // a free place and not the same search as a running one (told to the user)
    private bool CanStart(byte[] query)
    {
        bool full;
        lock (_gate)
        {
            full = _sessions.Count >= MaxSessions;
            if (!full && !IsStarted(query))
            {
                return true;
            }
        }
        Notify(full ? "Ya hay " + MaxSessions + " live searches abiertos, pará uno primero."
            : Resources.Resources.Main312_LiveDuplicate, NotificationStatus.Warning);
        return false;
    }

    // same json : same search (under the gate)
    private bool IsStarted(byte[] query)
    {
        foreach (var session in _sessions)
        {
            if (query.AsSpan().SequenceEqual(session.Query))
            {
                return true;
            }
        }
        return false;
    }

    // smallest number not used by a running live search (under the gate)
    private int GetFreeNumber()
    {
        for (int number = 1; number <= MaxSessions; number++)
        {
            var used = false;
            foreach (var session in _sessions)
            {
                used |= session.Number == number;
            }
            if (!used)
            {
                return number;
            }
        }
        return MaxSessions;
    }

    /// <summary>The criteria of the form are empty : nothing to listen to.</summary>
    internal void NotifyNoCriteria() => Notify(Resources.Resources.Main309_LiveNoCriteria, NotificationStatus.Warning);

    // the live search really started : the server accepted the session of the user
    private void OnAuthenticated(LiveSearchSession session)
        => Notify(session, Resources.Resources.Main300_LiveStarted, NotificationStatus.Success);

    // paused by the session : the user refines the search or resumes it
    private void OnTooBroad(LiveSearchSession session)
    {
        SendState();
        Notify(session, string.Format(Resources.Resources.Main318_LiveTooBroadPaused, MaxResultsPerMinute), NotificationStatus.Warning);
    }

    /// <summary>Live searches listening, oldest first.</summary>
    internal LiveSearchInfo[] GetSessions()
    {
        lock (_gate)
        {
            var sessions = new LiveSearchInfo[_sessions.Count];
            for (int i = 0; i < sessions.Length; i++)
            {
                var session = _sessions[i];
                sessions[i] = new(session.Number,
                    session.Label ?? string.Concat(Resources.Resources.Main297_Live, " ", session.Number.ToString()), session.IsPaused,
                    session.Criteria, session.History, session.Referer, session.SearchDetails);
            }
            return sessions;
        }
    }

    /// <summary>Stops a live search.</summary>
    internal void Stop(int number)
    {
        bool removed = false;
        lock (_gate)
        {
            for (int i = 0; i < _sessions.Count; i++)
            {
                if (_sessions[i].Number == number)
                {
                    _sessions[i].Stop();
                    _sessions.RemoveAt(i);
                    removed = true;
                    break;
                }
            }
            if (_sessions.Count is 0)
            {
                _isPaused = false;
            }
        }
        if (removed)
        {
            SendState();
        }
    }

    /// <summary>Pauses a live search (results skipped) or resumes it.</summary>
    internal void SetPaused(int number, bool paused)
    {
        lock (_gate)
        {
            foreach (var session in _sessions)
            {
                if (session.Number == number)
                {
                    session.IsPaused = paused;
                }
            }
        }
        SendState();
    }

    /// <summary>Stops all the live searches.</summary>
    internal void StopAll()
    {
        lock (_gate)
        {
            foreach (var session in _sessions)
            {
                session.Stop();
            }
            _sessions.Clear();
            _isPaused = false;
        }
        SendState();
    }

    /// <summary>Pauses all the live searches (results skipped) or resumes them all.</summary>
    internal void SetPausedAll(bool paused)
    {
        lock (_gate)
        {
            _isPaused = paused;
            foreach (var session in _sessions)
            {
                session.IsPaused = paused;
            }
        }
        SendState();
    }

    // the toasts show the number of their live search while several are running
    private void SendState()
    {
        var sessions = GetSessions();
        _toastState.HasSeveralLives = sessions.Length > 1;
        WeakReferenceMessenger.Default.Send(new LiveSearchStateMessage(sessions, IsPaused));
    }

    private async Task RunAsync(LiveSearchSession session)
    {
        var end = LiveSearchEnd.ConnectionLost;
        try
        {
            end = await session.RunAsync().ConfigureAwait(false);
        }
#if DEBUG
        catch (Exception ex)
        {
            _logger.LogDebug("Live search {Number} : error {Exception} {Message}", session.Number, ex.GetType().Name, ex.Message);
        }
#else
        catch (Exception)
        {
            // ended as a lost connection
        }
#endif
        finally
        {
            // ended by itself (not stopped or replaced) : the state has changed
            bool removed;
            lock (_gate)
            {
                removed = _sessions.Remove(session);
                if (removed && _sessions.Count is 0)
                {
                    _isPaused = false;
                }
            }
            if (removed)
            {
                SendState();
            }
            session.Dispose();
        }
#if DEBUG
        _logger.LogDebug("Live search {Number} : ended {End}, {Count} live result(s)", session.Number, end, session.ResultCount);
#endif

        var message = end switch
        {
            LiveSearchEnd.Refused => Resources.Resources.Main298_LiveNoSession,
            LiveSearchEnd.ConnectionLost => Resources.Resources.Main302_LiveConnectionLost,
            _ => null // stopped by the user : nothing to say
        };
        if (message is not null)
        {
            Notify(session, message, NotificationStatus.Error);
        }
    }

    // called by the receive loop of a session : waits for its turn
    private void OnResult(LiveSearchSession session, string token)
    {
        if (session.IsPaused)
        {
            return;
        }
        lock (_queue)
        {
            _queue.Add(session, token, Now);
            if (_pumping)
            {
                return;
            }
            _pumping = true;
        }
        _ = PumpAsync();
    }

    // one fetch at a time, until no result is waiting
    private async Task PumpAsync()
    {
        try
        {
            while (true)
            {
                var wait = _nextFetch - Now;
                var limit = _net.GetFetchWait(1, MaxFetchUsage);
                if (limit > wait)
                {
                    wait = limit;
                }
                if (wait > TimeSpan.Zero)
                {
                    lock (_queue)
                    {
                        _queue.DropExpired(Now);
                        if (_queue.Count is 0)
                        {
                            _pumping = false;
                            return;
                        }
                    }
                    await Task.Delay(wait < TimeSpan.FromMilliseconds(500) ? wait : TimeSpan.FromMilliseconds(500)).ConfigureAwait(false);
                    continue;
                }

                LiveSearchSession session;
                string token;
                lock (_queue)
                {
                    if (!_queue.TryTake(Now, out session, out token))
                    {
                        _pumping = false;
                        return;
                    }
                }
                bool listening;
                lock (_gate)
                {
                    listening = _sessions.Contains(session);
                }
                if (!listening)
                {
                    lock (_queue)
                    {
                        _queue.Forget(session);
                    }
                    continue;
                }
                if (session.IsPaused)
                {
                    continue;
                }
#if DEBUG
                _logger.LogDebug("Live search {Number} : result fetched", session.Number);
#endif
                _nextFetch = Now + FetchInterval;
                await FetchAsync(session, token).ConfigureAwait(false);
            }
        }
        catch (Exception)
        {
            // the next live result starts the loop again
            lock (_queue)
            {
                _pumping = false;
            }
        }
    }

    private async Task FetchAsync(LiveSearchSession session, string token)
    {
        try
        {
            // like the trade site : request of its script, from the page of the live search
            var body = await _net.SendHTTPBytes(ReadOnlyMemory<byte>.Empty, session.FetchUrl + token + "?query=" + session.SearchId,
                Client.Trade, isXml: true, session.Referer).ConfigureAwait(false);
            if (body.Length is 0)
            {
                return;
            }
            var data = _dm.Json.Deserialize<FetchData>(body, replace: true);
            var time = DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture); // the same for the items of a fetch
            var sound = true; // one sound for the items of a fetch
#if DEBUG
            var shown = 0;
#endif
            foreach (var info in data?.Result ?? [])
            {
                if (info?.Item is null || info.Listing is null)
                {
                    continue; // no longer listed
                }
                Show(new LiveItemViewModel(_dm, info, session.Number, session.Referer, _travelToHideout, _dismissToast, _tryPin, _toastState), sound);
                AddHistory(session, info, time);
                sound = false;
#if DEBUG
                shown++;
#endif
            }
#if DEBUG
            _logger.LogDebug("Live search {Number} : fetch {Results} result(s), {Toasts} toast(s)", session.Number, data?.Result?.Length ?? 0, shown);
#endif
        }
        catch (Exception ex)
        {
            // rate limit (429) included : its state, kept by the net service, is read by the next result
#if DEBUG
            _logger.LogDebug("Live search {Number} : fetch failed, {Exception} {Message}", session.Number, ex.GetType().Name, ex.Message);
#endif
            if (!session.FetchErrorShown)
            {
                session.FetchErrorShown = true;
                Notify(session, Resources.Resources.Error008_XFetch + " : " + ex.Message, NotificationStatus.Warning);
            }
        }
    }

    // listed in the tab of the live search as the results of a price check, the time it appeared instead of its age :
    // newest first, at most MaxHistory (one fetch at a time, see OnResult)
    private void AddHistory(LiveSearchSession session, FetchDataInfo info, string time)
    {
        var price = info.Listing.Price;
        if (price is null || price.Amount <= 0 || string.IsNullOrEmpty(price.Currency))
        {
            return;
        }
        var currency = _dm.GetCurrencyInfo(price.Currency.ReplaceCurrencyChars(), _dm.Config.Options.GameVersion is 1);
        var sale = new SaleInfo(price.Amount, PoeApiService.GetQuality(info), string.Empty, string.Empty,
            info.Listing.Account?.Name, info.Listing.HideoutToken);
        var history = session.History;
        history.Insert(0, new(_dm, info.Item, sale, currency, info.Listing.Account?.Status ?? default, time));
        while (history.Count > MaxHistory)
        {
            history.RemoveAt(history.Count - 1);
        }
    }

    /// <summary>Travel to the hideout of the seller of a live result : false when it failed (the error is displayed).</summary>
    /// <param name="referer">Page of its live search.</param>
    internal Task<bool> TravelToHideoutAsync(string hideoutToken, string referer) => _travelToHideout(hideoutToken, referer);

    // at most MaxToasts toasts of the live searches : the oldest disappear at once (no fading), before the new one is displayed
    private void Show(LiveItemViewModel item, bool sound)
    {
        List<string> dismiss = null;
        lock (_gate)
        {
            RemoveToast(item.Id); // same listing displayed again : replaced, not counted twice
            while (_toasts.Count >= MaxToasts)
            {
                (dismiss ??= []).Add(_toasts.Dequeue());
            }
        }
        if (dismiss is not null)
        {
            foreach (var id in dismiss)
            {
                _notif.Dismiss(id, fade: false);
            }
        }

        _notif.Show(new ToastNotification
        {
            Id = item.Id,
            Title = item.Title,
            Message = item.PriceText,
            Status = NotificationStatus.Information,
            Duration = ToastDuration,
            Content = item,
            PlaySound = sound,
            Placement = NotificationPlacement.LowerQuarterRight
        });

        // after it is displayed : the removal of the toast replaced (event) does not remove it
        lock (_gate)
        {
            _toasts.Enqueue(item.Id);
        }
    }

    private void DismissToast(string id) => _notif.Dismiss(id);

    // pinned : out of the MaxToasts toasts, displayed again at the top of the screen until it is closed (MaxPinned at most)
    private bool TryPin(LiveItemViewModel item)
    {
        lock (_gate)
        {
            if (_pinned.Count >= MaxPinned)
                return false;

            RemoveToast(item.Id);
        }

        _notif.Show(new ToastNotification
        {
            Id = item.Id,
            Title = item.Title,
            Message = item.PriceText,
            Status = NotificationStatus.Information,
            Duration = null,
            Content = item,
            Placement = NotificationPlacement.TopRight
        });

        // after the toast is displayed again : its removal (replaced by the pinned one) is not a closing
        bool full;
        lock (_gate)
        {
            _pinned.Add(item.Id);
            full = _pinned.Count >= MaxPinned;
        }
        _toastState.IsPinFull = full;
        return true;
    }

    // toast closed, expired or replaced : out of the toasts, a pinned one frees its place
    private void OnNotificationRemoved(object sender, string id)
    {
        bool full;
        lock (_gate)
        {
            if (!_pinned.Remove(id))
            {
                RemoveToast(id);
                return;
            }
            full = _pinned.Count >= MaxPinned;
        }
        _toastState.IsPinFull = full;
    }

    // the order of the others is kept (under the gate)
    private void RemoveToast(string removed)
    {
        var count = _toasts.Count;
        for (int i = 0; i < count; i++)
        {
            var id = _toasts.Dequeue();
            if (id != removed)
            {
                _toasts.Enqueue(id);
            }
        }
    }


    private void Notify(string message, NotificationStatus status)
        => _notif.Show(new ToastNotification(Resources.Resources.Main296_LiveSearch, message, status));

    // title : the live search, its number and its label (several live searches)
    private void Notify(LiveSearchSession session, string message, NotificationStatus status)
    {
        var title = string.Concat(Resources.Resources.Main296_LiveSearch, " ", session.Number.ToString());
        if (session.Label is not null)
        {
            title = string.Concat(title, " : ", session.Label);
        }
        _notif.Show(new ToastNotification(title, message, status));
    }

    public void Dispose()
    {
        _notif.NotificationRemoved -= OnNotificationRemoved;
        StopAll();
    }
}
