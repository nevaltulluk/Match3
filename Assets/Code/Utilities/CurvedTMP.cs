using TMPro;
using UnityEngine;

namespace Code.Utilities
{
    [ExecuteAlways]
    public class CurvedTMP : MonoBehaviour
    {
        public TMP_Text text;
        public float curveStrength = 0.002f;

        void LateUpdate()
        {
            if (!text) text = GetComponent<TMP_Text>();
            if (!text) return;

            text.ForceMeshUpdate();
            TMP_TextInfo textInfo = text.textInfo;

            float center = text.bounds.center.x;

            for (int i = 0; i < textInfo.characterCount; i++)
            {
                TMP_CharacterInfo charInfo = textInfo.characterInfo[i];

                if (!charInfo.isVisible)
                    continue;

                int vertexIndex = charInfo.vertexIndex;
                int materialIndex = charInfo.materialReferenceIndex;

                Vector3[] vertices =
                    textInfo.meshInfo[materialIndex].vertices;

                Vector3 bl = vertices[vertexIndex];
                Vector3 tr = vertices[vertexIndex + 2];
                float charCenterX = (bl.x + tr.x) * 0.5f;
                float charCenterY = (bl.y + tr.y) * 0.5f;

                float x = charCenterX - center;

                // Parabola y = -k x^2. Slope dy/dx = -2 k x is the tangent the letter should follow.
                float yOffset = -x * x * curveStrength;
                float angle = Mathf.Atan(-2f * x * curveStrength);
                float cos = Mathf.Cos(angle);
                float sin = Mathf.Sin(angle);

                for (int j = 0; j < 4; j++)
                {
                    Vector3 v = vertices[vertexIndex + j];
                    float dx = v.x - charCenterX;
                    float dy = v.y - charCenterY;

                    vertices[vertexIndex + j] = new Vector3(
                        charCenterX + dx * cos - dy * sin,
                        charCenterY + yOffset + dx * sin + dy * cos,
                        v.z);
                }
            }

            for (int i = 0; i < textInfo.meshInfo.Length; i++)
            {
                textInfo.meshInfo[i].mesh.vertices =
                    textInfo.meshInfo[i].vertices;

                text.UpdateGeometry(
                    textInfo.meshInfo[i].mesh, i);
            }
        }
    }
}
