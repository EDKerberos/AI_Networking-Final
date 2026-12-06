using System.Collections.Generic;
using UnityEngine;

public class RecoveryObjectsManager : MonoBehaviour
{
    public static RecoveryObjectsManager Instance { get; private set; }

    private readonly List<RecoveryObject> recoveryObjects = new();

    public IReadOnlyList<RecoveryObject> RecoveryObjects => recoveryObjects;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    public void Register(RecoveryObject recoveryObject)
    {
        if (recoveryObject == null || recoveryObjects.Contains(recoveryObject))
            return;

        recoveryObjects.Add(recoveryObject);
    }

    public void Unregister(RecoveryObject recoveryObject)
    {
        if (recoveryObject == null)
            return;

        recoveryObjects.Remove(recoveryObject);
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }
}
