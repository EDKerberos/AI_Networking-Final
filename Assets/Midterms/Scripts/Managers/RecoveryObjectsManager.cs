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

    private void Start()
    {
        RecoveryObject[] objects = FindObjectsByType<RecoveryObject>(FindObjectsSortMode.None);

        foreach (RecoveryObject obj in objects)
        {
            Register(obj);
        }
        
        /*
        Debug.Log(
            $"RecoveryObjectsManager: Registered {recoveryObjects.Count} recovery objects."
        );

        if (recoveryObjects.Count == 0)
        {
            Debug.LogError(
                "RecoveryObjectsManager: No recovery objects found!"
            );
        }*/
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
