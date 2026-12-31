using Content.Server._White.Hearing;
using Content.Server.Power.Components;
using Content.Server.Radio;
using Content.Server.Radio.Components;
using Content.Shared._White.TTS;
using Content.Shared.Ghost;
using Content.Shared.Language;
using Content.Shared.Language.Components;
using Content.Shared.Radio;
using Content.Shared.Radio.Components;
using Robust.Shared.Map;
using Robust.Shared.Player;

namespace Content.Server._White.TTS;

// ReSharper disable once InconsistentNaming
public sealed partial class TTSSystem
{
    /// <summary>
    /// Sends the generated TTS audio to every player and radio speaker currently listening on the channel.
    /// </summary>
    private void BroadcastRadioTts(
        EntityUid messageSource,
        RadioChannelPrototype channel,
        EntityUid radioSource,
        byte[] normal,
        byte[] obfuscated,
        LanguagePrototype language)
    {
        foreach (var receiver in GetRadioReceivers(messageSource, channel, radioSource))
        {
            // Skip the transmitting radio itself to avoid echoing the voice back to the speaker.
            if (receiver == radioSource)
                continue;

            // Held radios with an enabled speaker relay the voice in-world (the holder is part of that
            // audience, at distance zero), so check for a speaker before treating it as a personal listener.
            if (HasComp<RadioSpeakerComponent>(receiver))
            {
                // Intercom / wall-mounted / handheld radio speaker: relay the voice in-world near the speaker,
                // splitting listeners by whether they understand the language.
                var nilter = Filter.Empty();
                var lilter = Filter.Empty();
                foreach (var session in Filter.Pvs(receiver).Recipients)
                {
                    if (!session.AttachedEntity.HasValue)
                        continue;

                    var listenerUid = session.AttachedEntity.Value;
                    if (listenerUid == messageSource)
                        continue;

                    if (HasComp<DeafComponent>(listenerUid))
                        continue;

                    TryComp(listenerUid, out LanguageSpeakerComponent? lang);
                    if (_language.CanUnderstand(new(listenerUid, lang), language.ID))
                        nilter.AddPlayer(session);
                    else
                        lilter.AddPlayer(session);
                }

                RaiseNetworkEvent(new PlayTTSEvent(normal, GetNetEntity(receiver), false, true), nilter);
                RaiseNetworkEvent(new PlayTTSEvent(obfuscated, GetNetEntity(receiver), false, true), lilter);
            }
            else if (TryGetListeningEntity(receiver, out var listener))
            {
                // Don't echo the speaker's own voice back to them.
                if (listener == messageSource)
                    continue;

                if (!TryComp(listener, out ActorComponent? actor))
                    continue;

                if (HasComp<DeafComponent>(listener))
                    continue;

                TryComp(listener, out LanguageSpeakerComponent? lang);
                var data = _language.CanUnderstand(new(listener, lang), language.ID) ? normal : obfuscated;

                RaiseNetworkEvent(new PlayTTSEvent(data, null, false, true), actor.PlayerSession);
            }
        }
    }

    /// <summary>
    /// Resolves the actual radio entity that transmitted the message (the headset, or the entity itself for intrinsic radios).
    /// </summary>
    private bool TryGetRadioSource(EntityUid uid, RadioChannelPrototype channel, out EntityUid radioSource)
    {
        if (TryComp(uid, out WearingHeadsetComponent? wearing)
            && TryComp(wearing.Headset, out EncryptionKeyHolderComponent? keys)
            && keys.Channels.Contains(channel.ID))
        {
            radioSource = wearing.Headset;
            return true;
        }

        if (TryComp(uid, out IntrinsicRadioTransmitterComponent? intrinsic)
            && intrinsic.Channels.Contains(channel.ID))
        {
            radioSource = uid;
            return true;
        }

        radioSource = default;
        return false;
    }

    /// <summary>
    /// Resolves the player entity listening on a radio receiver, if any. Headsets are worn, so the listener is the
    /// receiver's parent; intrinsic radios are on the entity itself.
    /// </summary>
    private bool TryGetListeningEntity(EntityUid receiver, out EntityUid listener)
    {
        if (HasComp<ActorComponent>(receiver))
        {
            listener = receiver;
            return true;
        }

        var parent = Transform(receiver).ParentUid;
        if (parent.IsValid() && HasComp<ActorComponent>(parent))
        {
            listener = parent;
            return true;
        }

        listener = default;
        return false;
    }

    /// <summary>
    /// Returns every radio receiver that would currently receive a message on the given channel.
    /// This mirrors the filtering in <c>RadioSystem.SendRadioMessage</c> but lives here so that
    /// <c>RadioSystem</c> itself does not need to be modified.
    /// </summary>
    private List<EntityUid> GetRadioReceivers(
        EntityUid messageSource,
        RadioChannelPrototype channel,
        EntityUid radioSource,
        int? frequency = null)
    {
        var receivers = new List<EntityUid>();

        var sendAttemptEv = new RadioSendAttemptEvent(channel, radioSource);
        RaiseLocalEvent(ref sendAttemptEv);
        RaiseLocalEvent(radioSource, ref sendAttemptEv);
        if (sendAttemptEv.Cancelled)
            return receivers;

        var sourceMapId = Transform(radioSource).MapID;
        var hasActiveServer = HasActiveServer(sourceMapId, channel.ID);
        var hasMicro = HasComp<RadioMicrophoneComponent>(radioSource);

        var speakerQuery = GetEntityQuery<RadioSpeakerComponent>();
        var radioQuery = EntityQueryEnumerator<ActiveRadioComponent, TransformComponent>();

        if (frequency == null)
            frequency = _radio.GetFrequency(messageSource, channel);

        while (radioQuery.MoveNext(out var receiver, out var radio, out var transform))
        {
            if (!radio.ReceiveAllChannels)
            {
                if (!radio.Channels.Contains(channel.ID) ||
                    (TryComp<IntercomComponent>(receiver, out var intercom) &&
                        !intercom.SupportedChannels.Contains(channel.ID)))
                    continue;
            }

            if (!HasComp<GhostComponent>(receiver) && _radio.GetFrequency(receiver, channel) != frequency)
                continue;

            if (!channel.LongRange && transform.MapID != sourceMapId && !radio.GlobalReceive)
                continue;

            // don't need telecom server for long range channels or handheld radios and intercoms
            var needServer = !channel.LongRange && (!hasMicro || !speakerQuery.HasComponent(receiver));
            if (needServer && !hasActiveServer)
                continue;

            // check if message can be sent to specific receiver
            var attemptEv = new RadioReceiveAttemptEvent(channel, radioSource, receiver);
            RaiseLocalEvent(ref attemptEv);
            RaiseLocalEvent(receiver, ref attemptEv);
            if (attemptEv.Cancelled)
                continue;

            receivers.Add(receiver);
        }

        return receivers;
    }

    /// <summary>
    /// Mirrors <c>RadioSystem.HasActiveServer</c>.
    /// </summary>
    private bool HasActiveServer(MapId mapId, string channelId)
    {
        var servers = EntityQuery<TelecomServerComponent, EncryptionKeyHolderComponent, ApcPowerReceiverComponent, TransformComponent>();
        foreach (var (_, keys, power, transform) in servers)
        {
            if (transform.MapID == mapId &&
                power.Powered &&
                keys.Channels.Contains(channelId))
            {
                return true;
            }
        }

        return false;
    }
}
