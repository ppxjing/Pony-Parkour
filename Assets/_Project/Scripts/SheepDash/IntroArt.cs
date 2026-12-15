using UnityEngine;
using UnityEngine.UI;

namespace ToyDash
{
    // RanchCall is a 3 x 2 sheet. Rows are numbered from the top.
    public sealed class IntroArt : RawImage
    {
        internal void SelectCell(int column, int row)
        {
            texture = texture ? texture : Resources.Load<Texture2D>("RoundResults/RanchCall");
            uvRect = new Rect(column / 3f, (1 - row) * .5f, 1f / 3f, .5f);
        }

        internal void Speak(bool active, bool surprised, int row)
        {
            SelectCell(surprised ? 1 : 0, row);
            if(row==1) uvRect=new Rect(uvRect.xMax,uvRect.y,-uvRect.width,uvRect.height);
            color = active ? Color.white : new Color(.73f, .71f, .76f);
            float target = active ? 1f : .84f;
            rectTransform.localScale = Vector3.Lerp(rectTransform.localScale, Vector3.one * target,
                1 - Mathf.Exp(-18 * Time.unscaledDeltaTime));
        }
    }
}
