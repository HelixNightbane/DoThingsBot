using System;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using Decal.Adapter;
namespace DoThingsBot.Filter {
    [ComVisible(true)]
    [Guid("87B8F70B-6DA3-43F0-A68B-BBA326075802")]
    [FriendlyName("DoThingsBot Filter")]
    public class FilterCore : FilterBase {
        private readonly RelogScheduler scheduler = new RelogScheduler();
        private readonly Timer relogTimer = new Timer();
        private readonly List<string> characters = new List<string>();
        private uint totalSlots;
        private bool atCharacterSelection, loggedIn;
        private RelogRequest activeRequest;
        private DateTime lastHeartbeat = DateTime.MinValue, loginRequestedAt = DateTime.MinValue;
        private DateTime selectionClickAt = DateTime.MinValue;
        private DateTime characterSelectionReadyAt = DateTime.MinValue;
        private const int CharacterSelectionDelayMs = 3000;
        private bool waitingToEnter;
        protected override void Startup() {
            try
            {
                CharacterRosterStore.Clear();
            }
            catch (Exception ex)
            {
                FilterLog.Write(ex.ToString());
            }
            ServerDispatch += OnServerDispatch; ClientDispatch += OnClientDispatch;
            relogTimer.Interval = 500; relogTimer.Tick += OnRelogTimer; relogTimer.Start();
            FilterLog.Write("DTB Filter started.");
        }
        protected override void Shutdown() {
            try
            {
                CharacterRosterStore.Clear();
            }
            catch (Exception ex)
            {
                FilterLog.Write(ex.ToString());
            }
            ServerDispatch -= OnServerDispatch; ClientDispatch -= OnClientDispatch;
            relogTimer.Stop(); relogTimer.Tick -= OnRelogTimer; relogTimer.Dispose();
            try { FilterHeartbeat.Clear(); } catch (Exception ex) { FilterLog.Write(ex.ToString()); }
            FilterLog.Write("DTB Filter stopped.");
        }
        private void OnServerDispatch(object sender, NetworkMessageEventArgs e) {
            try {
                switch (e.Message.Type) {
                    case 0xF653:
                        loggedIn = false;
                        atCharacterSelection = false;
                        characterSelectionReadyAt = DateTime.MinValue;
                        waitingToEnter = false;

                        FilterLog.Write("Character logged out.");
                        break;
                    case 0xF658:
                        {
                            uint slots = e.Message.Value<uint>("slotCount");
                            uint count = e.Message.Value<uint>("characterCount");

                            var capturedCharacters = new List<string>();

                            for (int i = 0; i < count; i++)
                            {
                                capturedCharacters.Add(
                                    e.Message
                                        .Struct("characters")
                                        .Struct(i)
                                        .Value<string>("name"));
                            }

                            capturedCharacters.Sort(StringComparer.Ordinal);

                            characters.Clear();
                            characters.AddRange(capturedCharacters);
                            totalSlots = slots;

                            FilterLog.Write(
                                "Loaded " + characters.Count +
                                " of " + totalSlots + " character slots.");

                            try
                            {
                                CharacterRosterStore.Save(new CharacterRoster
                                {
                                    TotalSlots = totalSlots,
                                    Characters = characters.ToArray(),
                                    CapturedAtUtc = DateTime.UtcNow
                                });

                                FilterLog.Write("Account roster published.");
                            }
                            catch (Exception ex)
                            {
                                FilterLog.Write(
                                    "Failed to publish account roster: " + ex);
                            }

                            break;
                        }
                    case 0xF7E1:
                        if (!loggedIn && !atCharacterSelection)
                        {
                            atCharacterSelection = true;
                            characterSelectionReadyAt = DateTime.UtcNow;

                            FilterLog.Write(
                                "Character selection is ready. " +
                                "Waiting for UI to settle.");
                        }
                        break;
                    case 0xF746:
                        atCharacterSelection = false; waitingToEnter = false;
                        if (activeRequest != null && !scheduler.LoginRequested) { scheduler.MarkLoginRequested(); loginRequestedAt = DateTime.UtcNow; }
                        break;
                }
            } catch(Exception ex) { FilterLog.Write(ex.ToString()); }
        }
        private void OnClientDispatch(object sender, NetworkMessageEventArgs e) {
            try {
                if (e.Message.Type != 0xF7B1 || e.Message.Value<uint>("action") != 0x00A1 || loggedIn) return;
                loggedIn = true; atCharacterSelection = false;
                FilterLog.Write("Character materialized.");
                // Materialization is not proof of the requested character identity.
                // Do not use this as authorization to resume a customer job.
                if (activeRequest != null) { FilterLog.Write("Login observed; requested character: " + activeRequest.CharacterName + ". Verify identity manually."); ClearRelogRequest(); }
            } catch(Exception ex) { FilterLog.Write(ex.ToString()); }
        }
        private void ClearRelogRequest() {
            scheduler.Cancel(); activeRequest = null; waitingToEnter = false;
            loginRequestedAt = DateTime.MinValue; selectionClickAt = DateTime.MinValue;
            RelogRequestStore.Clear();
        }
        private void OnRelogTimer(object sender, EventArgs e) {
            try {
                var now = DateTime.UtcNow;
                if (now-lastHeartbeat > TimeSpan.FromSeconds(2)) { FilterHeartbeat.Write(); lastHeartbeat = now; }
                var request = RelogRequestStore.Load();
                if (request == null) { if (activeRequest != null) { scheduler.Cancel(); activeRequest = null; waitingToEnter = false; FilterLog.Write("Request cancelled."); } return; }
                if (activeRequest == null || activeRequest.RequestId != request.RequestId) {
                    scheduler.Cancel(); waitingToEnter = false;
                    if (string.IsNullOrWhiteSpace(request.RequestId) || string.IsNullOrWhiteSpace(request.CharacterName) || request.DelaySeconds < 0 || request.DelaySeconds > 3600 || now-request.CreatedAtUtc > TimeSpan.FromMinutes(65) || request.CreatedAtUtc > now.AddMinutes(1)) { FilterLog.Write("Invalid/stale request."); ClearRelogRequest(); return; }
                    activeRequest = request;
                    FilterLog.Write("Received login request for " + request.CharacterName + ", delay " + request.DelaySeconds + "s.");
                }
                if (scheduler.LoginRequested) {
                    if (now-loginRequestedAt > TimeSpan.FromSeconds(30)) { FilterLog.Write("Login attempt timed out."); ClearRelogRequest(); return; }
                    if (waitingToEnter && atCharacterSelection && !loggedIn && now-selectionClickAt >= TimeSpan.FromMilliseconds(2000)) { waitingToEnter = false; MouseHelper.Click(Core.Decal.Hwnd, 0x015C, 0x0185); }
                    return;
                }
                if (loggedIn || !atCharacterSelection) {
                    if (now-activeRequest.CreatedAtUtc > TimeSpan.FromSeconds(60)) { FilterLog.Write("Logout/selection timeout."); ClearRelogRequest(); }
                    return;
                }
                if (!scheduler.Pending) { scheduler.Schedule(activeRequest.CharacterName, activeRequest.DelaySeconds); FilterLog.Write("Countdown started: " + activeRequest.DelaySeconds + "s."); }
                if (!scheduler.ShouldLogin(atCharacterSelection)) return;
                if (characterSelectionReadyAt == DateTime.MinValue ||
                    now - characterSelectionReadyAt <
                        TimeSpan.FromMilliseconds(CharacterSelectionDelayMs))
                {
                    return;
                }
                int index = characters.FindIndex(n => string.Equals(n, activeRequest.CharacterName, StringComparison.OrdinalIgnoreCase));
                if (index < 0 || totalSlots == 0 || index >= totalSlots) { FilterLog.Write("Requested character not found."); ClearRelogRequest(); return; }
                scheduler.MarkLoginRequested(); loginRequestedAt = now;
                // ACManager reference coordinates. Test against your client layout.
                int y = (int)(209 + ((532-209)/(double)totalSlots)*(index+0.5));
                FilterLog.Write("Selecting " + characters[index] + " at row " + index + ", y=" + y);
                MouseHelper.Click(Core.Decal.Hwnd, 121, y);
                selectionClickAt = now; waitingToEnter = true;
            } catch (Exception ex) { FilterLog.Write(ex.ToString()); try { ClearRelogRequest(); } catch (Exception cleanup) { FilterLog.Write(cleanup.ToString()); } }
        }
    }
}
