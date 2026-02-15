using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CameraController : MonoBehaviour
{
    [Header("Follow Target")]
    [SerializeField] private Transform player;

    [Header("X Limits")]
    [SerializeField] private float minX = -10f;
    [SerializeField] private float maxX = 10f;

    [Header("Smoothing")]
    [SerializeField] private float followSpeed = 8f;

    private float fixedY;

    void Start()
    {
        transform.position = new Vector3(0,0, transform.position.z);
        fixedY = transform.position.y;
    }

    void Update()
    {
        if (player == null)
        {
            return;
        }

        float targetX = Mathf.Clamp(player.position.x, minX, maxX);
        float newX = Mathf.Lerp(transform.position.x, targetX, followSpeed * Time.deltaTime);

        Vector3 newPos = transform.position;
        newPos.x = newX;
        newPos.y = fixedY;
        transform.position = newPos;
    }
}
