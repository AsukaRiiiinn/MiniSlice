using MiniSlice.Gameplay.Combat;
using UnityEngine;

public class TestInput : MonoBehaviour
{
    private float _count = 0.05f;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {

    }

    // Update is called once per frame
    void Update()
    {
        _count -= Time.deltaTime;
        if (_count <= 0f)
        {

            _count = 0.5f;
        }
            
        CallDamageNumberNullPool();
    }

    private void CallDamageNumber()
    {
        GameObject.Find("DamageNumberSystem").GetComponent<DamageNumberSystem>().Spawn(11, Vector3.zero);
    }
        
    private void CallDamageNumberNullPool()
    {
        GameObject.Find("DamageNumberSystem").GetComponent<DamageNumberNullPool>().Spawn(11, Vector3.zero);
    }
}