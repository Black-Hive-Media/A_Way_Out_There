using UnityEngine;
using UnityEngine.InputSystem; // Must include this namespace

public class ShipSystemsManager : MonoBehaviour
{
    [SerializeField] private GameObject laserObject;
    [SerializeField] private GameObject tractorBeamObject;

    private Ship ship;

    /// <summary>The Pilot's buttons run the tools only while no Co-pilot is seated (step 11b).</summary>
    private bool PilotRunsTools
    {
        get
        {
            if (ship == null)
                TryGetComponent(out ship);
            return ship == null || !ship.HasCoPilot;
        }
    }

    public void OnSelectLaser(InputAction.CallbackContext context)
    {
        if (!PilotRunsTools)
            return;
        if (context.performed) 
        {
            SetSystemActive(true, false);
        }
        if (context.canceled)
        {
            SetSystemActive(false, false);
        }
    }

    // Called by your "SwitchToTractor" Input Action
    public void OnSelectTractor(InputAction.CallbackContext context)
    {
        if (!PilotRunsTools)
            return;
        if (context.performed) 
        {
            SetSystemActive(false, true);
        }
        if (context.canceled)
        {
           // SetSystemActive(false, false);
            
        }
    }

   public void SetSystemActive(bool useLaser, bool useTractorBeam)
    {
        laserObject.GetComponent<LaserController>().Fire(useLaser);            
        
        tractorBeamObject.GetComponent<TractorBeam>().DeployBeam(useTractorBeam);   
    }
}