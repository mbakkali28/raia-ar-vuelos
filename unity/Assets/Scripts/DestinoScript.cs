using UnityEngine;

// Marcador d'una ciutat de destinacio sobre el globus.
// La seleccio la fa GlobusControl (toc al marcador visible mes proper) o la llista del panell.
public class DestinoScript : MonoBehaviour
{
    [SerializeField] public string iata;
    [SerializeField] public string ciutat;
    [SerializeField] public float latObject;
    [SerializeField] public float lonObject;
}
