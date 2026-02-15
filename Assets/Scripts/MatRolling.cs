using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class MatRolling : MonoBehaviour
{
    private Material mat;
    void Start()
    {
        mat = GetComponent<RawImage>().material;
        mat.mainTextureOffset = Vector2.zero;
    }

    // Update is called once per frame
    void Update()
    {
        mat.mainTextureOffset += new Vector2(0.1f * Time.deltaTime, 0);
    }
}
