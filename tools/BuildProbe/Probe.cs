using UnityEngine;
public class Probe : MonoBehaviour {
    void Awake() {
        var t = typeof(GameItem);
        Debug.Log("probe " + t.FullName);
    }
}
