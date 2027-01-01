using System.Threading;
using System.Threading.Tasks;


namespace Content.Server._White.TTS;

// ReSharper disable once InconsistentNaming
public sealed partial class TTSSystem
{
    private readonly Dictionary<string, Task<byte[]?>> _ttsTasks = new();
    private readonly SemaphoreSlim _lock = new(1, 1);

    // ReSharper disable once InconsistentNaming
    private async Task<byte[]?> GenerateTTS(string text, string speaker, bool isWhisper = false)
    {
        var textSanitized = Sanitize(text);
        if (string.IsNullOrEmpty(textSanitized))
            return null;

        if (char.IsLetter(textSanitized[^1]))
            textSanitized += ".";

        var ssmlTraits = SoundTraits.RateFast;
        if (isWhisper)
            ssmlTraits = SoundTraits.PitchVerylow;

        var textSsml = ToSsmlText(textSanitized, ssmlTraits);

        // Создаем уникальный ключ на основе всех аргументов
        var taskKey = $"{textSanitized}_{speaker}_{isWhisper}";

        // Получаем или создаём задачу под семафором, но не ожидаем её под семафором
        Task<byte[]?> task;
        await _lock.WaitAsync();
        try
        {
            if (!_ttsTasks.TryGetValue(taskKey, out task!))
            {
                task = _ttsManager.ConvertTextToSpeech(speaker, textSsml);
                _ttsTasks[taskKey] = task;
            }
        }
        finally
        {
            _lock.Release();
        }

        try
        {
            return await task;
        }
        finally
        {
            // Удаляем задачу из словаря независимо от результата
            await _lock.WaitAsync();
            try
            {
                if (_ttsTasks.TryGetValue(taskKey, out var current) && ReferenceEquals(current, task))
                    _ttsTasks.Remove(taskKey);
            }
            finally
            {
                _lock.Release();
            }
        }
    }
}
