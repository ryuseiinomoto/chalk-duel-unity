// 振動（iPhone だけ。docs/thumb-pad-design.md、つかみの設計 4 章）。
// C# の窓口は Assets/ChalkDuel/Game/Feel/Haptics.cs。
//
// - ChalkHapticImpact(style): ための段の振動。style: 0 = 軽い、1 = 中くらい、2 = 重い（UIImpactFeedbackGenerator）。
// - ChalkHapticTransient(intensity, sharpness): 短い1回。強さ・鋭さは 0〜1。
// - ChalkHapticPlay(n, times, intensities, sharpnesses, durations): 短い並び。
//   time は始まりからの秒。duration が 0 なら短い1回（transient）、0 より大きければその秒数だけ続く振動（continuous）。
// - ChalkHapticStop(): いま鳴っている並びを止める。
//
// 強さと鋭さを指定できる振動は Core Haptics（CHHapticEngine）で出す。エンジンは1つだけ作って使い回す。
// Core Haptics が使えない端末やエラーのときは、UIImpactFeedbackGenerator の強さ指定で代わりに出す。
// 振動の出ない端末（iPad など）では UIKit が何もしない。どの場合も落ちないようにする。
// Unity のメインスレッドから何度呼んでもよい（重い処理は専用のキューで行い、呼んだ側は待たない）。
// 最低の iOS は 15.0（ProjectSettings）なので、Core Haptics（iOS 13 から）はそのまま使える。
// リンクに CoreHaptics.framework が要る（ChalkHaptics.mm.meta の FrameworkDependencies）。
// Unity の Xcode プロジェクトは Objective-C の例外を切っている（GCC_ENABLE_OBJC_EXCEPTIONS = NO）ので、
// このファイルだけ -fobjc-exceptions を付けてコンパイルする（.meta の CompileFlags）。付けないと @try がエラーになる。
#import <UIKit/UIKit.h>
#import <CoreHaptics/CoreHaptics.h>

namespace
{
    // 1回に受け取る並びの長さの上限
    const int kMaxEvents = 16;

    struct HapticEventData
    {
        float time;
        float intensity;
        float sharpness;
        float duration;
    };

    // block にそのまま写して渡すための入れ物
    struct HapticPack
    {
        HapticEventData ev[kMaxEvents];
        int n;
    };

    float Clamp01(float v)
    {
        if (!(v > 0.0f)) return 0.0f; // NaN もここで 0 にする
        return v > 1.0f ? 1.0f : v;
    }

    float ClampTime(float v)
    {
        if (!(v > 0.0f)) return 0.0f;
        return v > 5.0f ? 5.0f : v;
    }

    // 振動の処理はすべてこのキューで行う（エンジンと再生中の player はここでだけ触る）
    dispatch_queue_t HapticQueue()
    {
        static dispatch_queue_t q;
        static dispatch_once_t once;
        dispatch_once(&once, ^{
            q = dispatch_queue_create("chalkduel.haptics", DISPATCH_QUEUE_SERIAL);
        });
        return q;
    }

    CHHapticEngine *gEngine = nil;
    id<CHHapticPatternPlayer> gPlayer = nil;
    bool gEngineRunning = false;
    // Core Haptics が使えないと分かったら true にして、以後は UIKit だけを使う
    bool gCoreHapticsUnavailable = false;

    // UIKit の強さ指定つき振動を delay 秒あとにメインキューで出す。Core Haptics が使えないときの代わり。
    void ImpactFallback(float intensity, float delay)
    {
        float k = Clamp01(intensity);
        if (k <= 0.0f) return;
        dispatch_time_t when = dispatch_time(DISPATCH_TIME_NOW, (int64_t)(ClampTime(delay) * NSEC_PER_SEC));
        dispatch_after(when, dispatch_get_main_queue(), ^{
            @try
            {
                // 強さに合わせて種類も選ぶ（重い種類のほうが低く太い）
                UIImpactFeedbackStyle s = k < 0.4f ? UIImpactFeedbackStyleLight
                                        : k < 0.75f ? UIImpactFeedbackStyleMedium
                                                    : UIImpactFeedbackStyleHeavy;
                UIImpactFeedbackGenerator *g = [[UIImpactFeedbackGenerator alloc] initWithStyle:s];
                [g prepare];
                [g impactOccurredWithIntensity:k];
            }
            @catch (NSException *x)
            {
                // 振動が出せなくても遊びは続ける
            }
        });
    }

    void PlayFallback(const HapticPack &p)
    {
        for (int i = 0; i < p.n; i++) ImpactFallback(p.ev[i].intensity, p.ev[i].time);
    }

    // エンジンを用意して動かす（HapticQueue の上でだけ呼ぶ）。使えなければ false。
    bool EnsureEngine()
    {
        if (gCoreHapticsUnavailable) return false;
        if (gEngine == nil)
        {
            if (!CHHapticEngine.capabilitiesForHardware.supportsHaptics)
            {
                gCoreHapticsUnavailable = true;
                return false;
            }
            NSError *err = nil;
            CHHapticEngine *engine = [[CHHapticEngine alloc] initAndReturnError:&err];
            if (engine == nil || err != nil)
            {
                gCoreHapticsUnavailable = true;
                return false;
            }
            engine.playsHapticsOnly = YES;
            engine.autoShutdownEnabled = NO;
            // 止まった（アプリが裏に回った・音の割り込みなど）ら、次に鳴らすときに動かし直す
            engine.stoppedHandler = ^(CHHapticEngineStoppedReason reason) {
                (void)reason;
                dispatch_async(HapticQueue(), ^{
                    gEngineRunning = false;
                    gPlayer = nil;
                });
            };
            // 振動のサーバーが作り直されたら、こちらもすぐ動かし直す（だめなら次に鳴らすときにもう一度）
            engine.resetHandler = ^{
                dispatch_async(HapticQueue(), ^{
                    gEngineRunning = false;
                    gPlayer = nil;
                    if (gEngine == nil) return;
                    @try
                    {
                        NSError *e = nil;
                        if ([gEngine startAndReturnError:&e] && e == nil) gEngineRunning = true;
                    }
                    @catch (NSException *x)
                    {
                        gEngineRunning = false;
                    }
                });
            };
            gEngine = engine;
        }
        if (!gEngineRunning)
        {
            NSError *err = nil;
            if (![gEngine startAndReturnError:&err] || err != nil) return false;
            gEngineRunning = true;
        }
        return true;
    }

    // Core Haptics で並びを鳴らす（HapticQueue の上でだけ呼ぶ）。うまくいかなければ false。
    bool PlayCore(const HapticPack &p)
    {
        if (!EnsureEngine()) return false;
        NSMutableArray<CHHapticEvent *> *events = [NSMutableArray arrayWithCapacity:p.n];
        for (int i = 0; i < p.n; i++)
        {
            const HapticEventData &d = p.ev[i];
            CHHapticEventParameter *pi = [[CHHapticEventParameter alloc]
                initWithParameterID:CHHapticEventParameterIDHapticIntensity
                              value:Clamp01(d.intensity)];
            CHHapticEventParameter *ps = [[CHHapticEventParameter alloc]
                initWithParameterID:CHHapticEventParameterIDHapticSharpness
                              value:Clamp01(d.sharpness)];
            NSTimeInterval t = ClampTime(d.time);
            float len = ClampTime(d.duration);
            CHHapticEvent *e;
            if (len > 0.0f)
            {
                e = [[CHHapticEvent alloc] initWithEventType:CHHapticEventTypeHapticContinuous
                                                  parameters:@[ pi, ps ]
                                                relativeTime:t
                                                    duration:len];
            }
            else
            {
                e = [[CHHapticEvent alloc] initWithEventType:CHHapticEventTypeHapticTransient
                                                  parameters:@[ pi, ps ]
                                                relativeTime:t];
            }
            [events addObject:e];
        }
        NSError *err = nil;
        CHHapticPattern *pattern = [[CHHapticPattern alloc] initWithEvents:events parameters:@[] error:&err];
        if (pattern == nil || err != nil) return false;
        id<CHHapticPatternPlayer> player = [gEngine createPlayerWithPattern:pattern error:&err];
        if (player == nil || err != nil) return false;
        if (![player startAtTime:CHHapticTimeImmediate error:&err] || err != nil)
        {
            // エンジンが知らないうちに止まっていたかもしれないので、次は動かし直す
            gEngineRunning = false;
            return false;
        }
        gPlayer = player;
        return true;
    }

    // 並びを専用キューへ渡す。C# の配列は呼んだあとに消えるので、ここで写してから渡す。
    void Submit(const HapticPack &src)
    {
        if (src.n <= 0) return;
        HapticPack pack = src; // block には値で写る
        dispatch_async(HapticQueue(), ^{
            bool ok = false;
            @try
            {
                ok = PlayCore(pack);
            }
            @catch (NSException *x)
            {
                ok = false;
                gEngineRunning = false;
            }
            if (!ok) PlayFallback(pack);
        });
    }
}

extern "C" void ChalkHapticImpact(int style)
{
    dispatch_async(dispatch_get_main_queue(), ^{
        @try
        {
            UIImpactFeedbackStyle s = style <= 0 ? UIImpactFeedbackStyleLight
                                    : style == 1 ? UIImpactFeedbackStyleMedium
                                                 : UIImpactFeedbackStyleHeavy;
            UIImpactFeedbackGenerator *g = [[UIImpactFeedbackGenerator alloc] initWithStyle:s];
            [g prepare];
            [g impactOccurred];
        }
        @catch (NSException *x)
        {
        }
    });
}

extern "C" void ChalkHapticTransient(float intensity, float sharpness)
{
    HapticPack p;
    p.ev[0] = { 0.0f, intensity, sharpness, 0.0f };
    p.n = 1;
    Submit(p);
}

extern "C" void ChalkHapticPlay(int n, const float *times, const float *intensities,
                                const float *sharpnesses, const float *durations)
{
    if (n <= 0 || times == nullptr || intensities == nullptr || sharpnesses == nullptr || durations == nullptr) return;
    if (n > kMaxEvents) n = kMaxEvents;
    HapticPack p;
    for (int i = 0; i < n; i++)
        p.ev[i] = { times[i], intensities[i], sharpnesses[i], durations[i] };
    p.n = n;
    Submit(p);
}

extern "C" void ChalkHapticStop()
{
    dispatch_async(HapticQueue(), ^{
        if (gPlayer == nil) return;
        @try
        {
            NSError *err = nil;
            [gPlayer stopAtTime:CHHapticTimeImmediate error:&err];
        }
        @catch (NSException *x)
        {
        }
        gPlayer = nil;
    });
}
