using ManicMiner.Remake;
using Microsoft.Xna.Framework.Audio;

namespace ManicMiner.Audio;

public static class GameAudio
{
    public static void Update(DynamicSoundEffectInstance audio, MinerGame game, short[] samples, byte[] bytes, int rate)
    {
        if (game.IsPaused)
        {
            if (audio.State == SoundState.Playing) audio.Pause();
            return;
        }

        if (audio.State == SoundState.Paused) audio.Resume();
        if (audio.PendingBufferCount >= 4) return;
        game.Sound.Render(samples, samples.Length, rate);
        Buffer.BlockCopy(samples, 0, bytes, 0, bytes.Length);
        audio.SubmitBuffer(bytes);
    }
}
