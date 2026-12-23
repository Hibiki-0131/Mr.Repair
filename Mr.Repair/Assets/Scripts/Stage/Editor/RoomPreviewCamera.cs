using UnityEngine;

/// <summary>
/// 3Dプレビューの視点。横の向き（yaw）と見下ろす角度（pitch）と拡大率を持ち、
/// 部屋の中の点を、プレビューの画面の位置と奥行きに変える。
///
/// 回転の計算には Quaternion を使う。UnityEngine にあるので、新しく何かに頼ることはない。
/// 視点を動かすアニメーションでは、Quaternion.Slerp ではなく角度を補間する。
/// Slerp は2つの向きの最短経路を通るため、yaw と pitch が同時に変わると途中で画面が傾く。
/// 角度を補間すれば、床はいつも水平のまま回るので、見ている人が迷わない。
/// </summary>
public class RoomPreviewCamera
{
    public const float DefaultYaw = -40f;
    public const float DefaultPitch = 35f;
    public const float TopPitch = 89.9f; // 真上。90 ちょうどにすると、横の向きが決まらなくなる
    public const float SidePitch = 5f;

    private const float MinPitch = -10f;
    private const float AnimationSeconds = 0.3f;

    public float Yaw { get; private set; } = DefaultYaw;
    public float Pitch { get; private set; } = DefaultPitch;
    public float Zoom { get; private set; } = 1f;

    public bool IsAnimating => animStart >= 0;

    private double animStart = -1;
    private float fromYaw, fromPitch, toYaw, toPitch;

    // ================================
    // 操作
    // ================================

    /// <summary>ドラッグで回す。動かした量はピクセル</summary>
    public void Drag(Vector2 delta)
    {
        animStart = -1; // アニメーション中でも、触ったらそちらを優先
        Yaw += delta.x * 0.5f;
        Pitch = Mathf.Clamp(Pitch + delta.y * 0.5f, MinPitch, TopPitch);
    }

    /// <summary>ホイールで拡大・縮小</summary>
    public void Scroll(float delta)
    {
        Zoom = Mathf.Clamp(Zoom * (1f - delta * 0.05f), 0.4f, 3f);
    }

    /// <summary>決まった視点へ、なめらかに動く</summary>
    public void AnimateTo(float yaw, float pitch, double now)
    {
        // 遠回りしないように、今の向きから ±180° 以内の同じ向きを選ぶ
        float target = Yaw + Mathf.DeltaAngle(Yaw, yaw);
        StartAnimation(target, pitch, now);
    }

    /// <summary>今の向きから、横に90°回す</summary>
    public void RotateQuarter(double now)
    {
        float baseYaw = IsAnimating ? toYaw : Yaw; // 連打したら、続けて90°ずつ回す
        StartAnimation(baseYaw + 90f, IsAnimating ? toPitch : Pitch, now);
    }

    /// <summary>アニメーションを進める。まだ動いているなら true</summary>
    public bool Tick(double now)
    {
        if (!IsAnimating) return false;

        float t = Mathf.Clamp01((float)((now - animStart) / AnimationSeconds));
        float eased = 1f - (1f - t) * (1f - t) * (1f - t); // 最後にゆっくり止まる

        Yaw = Mathf.Lerp(fromYaw, toYaw, eased);
        Pitch = Mathf.Lerp(fromPitch, toPitch, eased);

        if (t >= 1f)
        {
            animStart = -1;
            Yaw = Mathf.Repeat(Yaw, 360f);
        }
        return IsAnimating;
    }

    private void StartAnimation(float yaw, float pitch, double now)
    {
        fromYaw = Yaw;
        fromPitch = Pitch;
        toYaw = yaw;
        toPitch = pitch;
        animStart = now;
    }

    // ================================
    // 位置の変換
    // ================================

    /// <summary>
    /// 部屋の中の点を、画面の位置（x, y）と奥行き（z、大きいほど奥）に変える。
    /// center は部屋の中心、screenCenter は描く場所の中心、scale は1マスのピクセル数。
    /// </summary>
    public Vector3 Project(Vector3 point, Vector3 center, Vector2 screenCenter, float scale)
    {
        Vector3 v = Rotation * (point - center);
        return new Vector3(screenCenter.x + v.x * scale * Zoom, screenCenter.y - v.y * scale * Zoom, v.z);
    }

    /// <summary>向きだけを変える（面がこちらを向いているかを調べるのに使う）</summary>
    public Vector3 RotateDirection(Vector3 direction)
    {
        return Rotation * direction;
    }

    // 部屋を横に yaw 回してから、手前に pitch 倒す。カメラは +z の方向を見ている
    private Quaternion Rotation =>
        Quaternion.AngleAxis(-Pitch, Vector3.right) * Quaternion.AngleAxis(Yaw, Vector3.up);
}
