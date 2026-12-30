using Godot;

// Smooth travel between hand positions. While the task stays the same the hand follows exactly;
// when the task changes it travels there on a soft curve, starting from where it is now.
public class HandMotion
{
    private int _task = -1;
    private float _t = 1f, _time = 0.3f, _lift;
    private Transform3D _from, _now; // kept relative to the eyes, so turning the head never leaves the hand behind

    public Transform3D Update(int task, Transform3D goal, Transform3D eyes, float dt, float time = 0.3f, float lift = 0.035f)
    {
        if (_task == -1)
            _now = eyes.AffineInverse() * goal;
        if (task != _task)
        {
            _from = _now;
            _t = _task == -1 ? 1f : 0f;
            _task = task;
            _time = time;
            _lift = lift;
        }
        _t = Mathf.Min(1f, _t + dt / _time);

        Transform3D place = goal;
        if (_t < 1f)
        {
            float s = _t * _t * _t * (_t * (_t * 6f - 15f) + 10f); // starts and stops gently
            place = (eyes * _from).InterpolateWith(goal, s);
            place.Origin += Vector3.Up * Mathf.Sin(s * Mathf.Pi) * _lift;
        }
        _now = eyes.AffineInverse() * place;
        return place;
    }
}
