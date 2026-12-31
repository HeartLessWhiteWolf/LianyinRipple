namespace Ripple;

public sealed record SavedVoice(string Id, string Name, string Artwork, Tone Initial, Tone Settings);
internal sealed record VoiceChoice(string Id, string Name)
{
    public override string ToString() => Name;
}

public sealed partial class Library
{
    public Dictionary<string, Tone> VoiceChanges { get; set; } = new();
    public List<SavedVoice> Voices { get; set; } = new();

    internal IEnumerable<VoiceChoice> VoiceChoices() =>
        Tone.Presets.Keys.Append(Tone.Custom).Select(k => new VoiceChoice(k, k))
            .Concat(Voices.Select(v => new VoiceChoice(v.Id, v.Name)));
    internal bool HasVoice(string id) => id == Tone.Custom || Tone.Presets.ContainsKey(id) || Voices.Exists(v => v.Id == id);
    internal string VoiceName(string id) => Voices.Find(v => v.Id == id)?.Name ?? (HasVoice(id) ? id : "音色已移除");
    internal SavedVoice? SelectedVoice => Voices.Find(v => v.Id == Preset);
    internal string ArtKey => SelectedVoice?.Artwork ?? Preset;
    internal Tone InitialTone => SelectedVoice?.Initial ?? Tone.Presets.GetValueOrDefault(Preset) ?? new Tone();
    internal Tone ToneNow => SelectedVoice?.Settings ?? (Preset == Tone.Custom ? CustomTone :
        VoiceChanges.GetValueOrDefault(Preset) ?? Tone.Presets[Preset]);

    internal void SetTone(Tone settings)
    {
        var value = settings.Safe();
        int index = Voices.FindIndex(v => v.Id == Preset);
        if (index >= 0) Voices[index] = Voices[index] with { Settings = value };
        else if (Preset == Tone.Custom) CustomTone = value;
        else if (value == Tone.Presets[Preset]) VoiceChanges.Remove(Preset);
        else VoiceChanges[Preset] = value;
    }

    internal string? StoreVoice(string text, bool rename)
    {
        var name = text.Trim();
        if (name.Length is < 1 or > 24 || name.Any(char.IsControl)) return "请填写 1 至 24 个字符的音色名称";
        if (VoiceChoices().Any(v => (!rename || v.Id != Preset) && string.Equals(v.Name, name, StringComparison.OrdinalIgnoreCase)))
            return "已有同名音色，请换个名称";
        if (rename)
        {
            int index = Voices.FindIndex(v => v.Id == Preset);
            if (index < 0) return "内置音色不能改名";
            Voices[index] = Voices[index] with { Name = name };
        }
        else
        {
            var voice = new SavedVoice(Guid.NewGuid().ToString("N"), name, ArtKey, ToneNow, ToneNow);
            Voices.Add(voice);
            Preset = voice.Id;
        }
        return null;
    }

    internal bool DeleteVoice(string id)
    {
        if (Rules.Exists(r => r.Action == SpeechAction.ChangeVoice && r.Target == id)) return false;
        if (Voices.RemoveAll(v => v.Id == id) == 0) return false;
        if (Preset == id) Preset = Tone.Custom;
        return true;
    }

    void ValidateVoices()
    {
        CustomTone = CustomTone?.Safe() ?? new();
        VoiceChanges = (VoiceChanges ?? new()).Where(kv => Tone.Presets.ContainsKey(kv.Key) && kv.Value != null)
            .ToDictionary(kv => kv.Key, kv => kv.Value.Safe());
        var names = Tone.Presets.Keys.Append(Tone.Custom).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Voices = (Voices ?? []).Where(v => v != null && Guid.TryParseExact(v.Id, "N", out _) &&
                v.Settings != null && v.Initial != null && !string.IsNullOrWhiteSpace(v.Name))
            .DistinctBy(v => v.Id).Where(v => names.Add(v.Name.Trim()))
            .Select(v => v with { Name = v.Name.Trim(), Settings = v.Settings.Safe(), Initial = v.Initial.Safe(),
                Artwork = v.Artwork != null && Tone.Presets.ContainsKey(v.Artwork) ? v.Artwork : Tone.Custom }).ToList();
        if (Preset == null || !HasVoice(Preset)) Preset = "机器人";
    }
}
