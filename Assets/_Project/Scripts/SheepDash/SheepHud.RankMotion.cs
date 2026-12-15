using UnityEngine;

namespace ToyDash
{
    public sealed partial class SheepHud
    {
        private static void AttachToRow(RectTransform item, RectTransform parent)
        {
            Vector2 local=item.anchoredPosition-parent.anchoredPosition;
            item.SetParent(parent,false);
            item.anchoredPosition=local;
        }

        // Snapshot the displaced viewer before a new ID is bound to this slot.
        // Exit cards have no rank in the ledger and never start an avatar download.
        private void PrepareRankExits(bool reset)
        {
            for(int i=0;i<rankRows.Length;i++)
            {
                var old=rankRows[i];
                var exit=exits[i];
                if(reset)
                {
                    exit.Moving=false;
                    exit.Content.gameObject.SetActive(false);
                    exit.Photo.texture=null;
                    continue;
                }
                if(old.Id==null) continue;
                bool retained=false;
                for(int j=0;j<3;j++)
                {
                    arena.Gifts.Leader(i/3,j,out string id);
                    if(id==old.Id) { retained=true; break; }
                }
                if(retained) continue;
                exit.Name.font=old.Name.font;
                exit.Name.text=old.Name.text;
                exit.Initial.font=old.Initial.font;
                exit.Initial.text=old.Initial.text;
                exit.Initial.enabled=old.Initial.enabled;
                exit.Coins.text=old.Coins.text;
                exit.Photo.texture=old.Photo.texture;
                exit.Photo.enabled=old.Photo.enabled;
                exit.Fallback.color=old.Fallback.color;
                exit.Start=Time.time;
                exit.From=old.Content.anchoredPosition;
                exit.Moving=true;
                exit.Content.gameObject.SetActive(true);
                exit.Content.SetAsFirstSibling();
            }
        }

        private void AnimateRankExits(float now)
        {
            bool trim=false;
            for(int i=0;i<exits.Length;i++)
            {
                var exit=exits[i];
                if(!exit.Moving) continue;
                float t=Mathf.Clamp01((now-exit.Start)/.28f);
                float ease=t*t;
                exit.Content.anchoredPosition=exit.From+new Vector2(i<3?-176:176,-28)*ease;
                exit.Content.localScale=Vector3.one*(1-.23f*t);
                exit.Opacity.alpha=1-Mathf.SmoothStep(0,1,t);
                if(t<1) continue;
                exit.Content.gameObject.SetActive(false);
                exit.Photo.texture=null;
                exit.Moving=false;
                trim=true;
            }
            if(trim) TrimRankAvatars();
        }

        // Read the six old identities and their live positions before rebinding any row.
        private void PrepareRankMoves(bool reset)
        {
            PrepareRankExits(reset);
            bool changed=false;
            for(int i=0;i<rankRows.Length;i++)
            {
                var row=rankRows[i];
                int side=i/3;
                var viewer=arena.Gifts.Leader(side,i%3,out string id);
                long amount=viewer?.Score(side) ?? 0;
                if(!reset && id==row.Id)
                {
                    if(amount>row.Amount) row.BumpUntil=Time.time+.28f;
                    row.Amount=amount;
                    continue;
                }

                row.Amount=amount;
                changed=true;
                row.BumpUntil=0;
                row.Moving=!reset && id!=null;
                row.Crown=i%3==0 && row.Id!=null;
                row.Start=Time.time;
                int old=-1;
                for(int j=side*3;j<side*3+3;j++)
                    if(rankRows[j].Id==id) { old=j; break; }
                row.New=old<0;
                row.Rising=old<0 || old>i;
                row.Entering=row.New && rankRows[side*3+2].Id!=null;
                if(row.Entering)
                {
                    // Below the visible third card, even for a leap straight to first.
                    row.From=new Vector2(0,-227)-RowPosition(i);
                    row.Start+=.10f;
                    row.Duration=.36f+.09f*(2-i%3);
                }
                else
                {
                    row.Duration=row.New ? .29f : Mathf.Abs(old-i)==2 ? .42f : .34f;
                    row.From=row.New ? new Vector2(side==0 ? -66 : 66,8)
                        : rankRows[old].Content.anchoredPosition-RowPosition(i);
                }
            }
            if(!changed) return;
            // The medal travels with the row. Promoted cards cross in front.
            for(int i=0;i<rankRows.Length;i++)
            {
                var row=rankRows[i];
                if(!row.Moving && row.BumpUntil<=0) SettleRow(row,i);
                else if(row.Moving && row.Rising) row.Content.SetAsLastSibling();
            }

        }

        private static Vector2 RowPosition(int i) => new Vector2(0,70-99*(i%3));

        private static void SettleRow(RankRow row,int i)
        {
            row.Moving=false;
            row.Backing.enabled=false;
            row.Content.anchoredPosition=RowPosition(i);
            row.Content.localScale=row.Medal.localScale=Vector3.one;
            row.Medal.localRotation=Quaternion.identity;
            row.Opacity.alpha=1;
            row.Coins.rectTransform.localScale=Vector3.one*.5f;
            foreach(var star in row.Stars) star.enabled=false;
        }

        private void AnimateRanks()
        {
            float now=Time.time;
            AnimateRankExits(now);
            for(int i=0;i<rankRows.Length;i++)
            {
                var row=rankRows[i];
                if(row.BumpUntil>0)
                {
                    float b=Mathf.Clamp01((row.BumpUntil-now)/.28f);
                    row.Coins.rectTransform.localScale=Vector3.one*(.5f+.11f*b*Mathf.Sin(b*Mathf.PI));
                    if(b<=0) row.BumpUntil=0;
                }
                if(!row.Moving) continue;
                float age=now-row.Start;
                row.Backing.enabled=age<row.Duration;
                float t=Mathf.Clamp01(age/row.Duration);
                float arc=Mathf.Sin(Mathf.PI*t);
                float lift=(i<3?1:-1)*(row.Rising?1:-1);
                float travel=row.New && !row.Entering ? 1-Mathf.Pow(1-t,3) : Mathf.SmoothStep(0,1,t);
                var offset=row.From*(1-travel);
                offset.x+=lift*arc*(row.Entering ? 3 : row.New ? 6 : 10);
                row.Content.anchoredPosition=RowPosition(i)+offset;
                row.Opacity.alpha=row.Entering ? Mathf.SmoothStep(0,1,t*3) : row.New ? Mathf.SmoothStep(0,1,t*2.2f)
                    : 1-arc*(row.Rising ? .08f : .84f);

                float land=Mathf.Clamp01((age-row.Duration+.07f)/(row.Crown?.55f:.34f));
                float punch=Mathf.Sin(land*Mathf.PI*2.4f)*Mathf.Exp(-4*land);
                row.Content.localScale=Vector3.one*(1+arc*(row.Rising?-.04f:-.14f)+punch*(row.Crown?.17f:.09f));
                row.Medal.localScale=Vector3.one*(1+(row.Rising ? punch*(row.Crown?.85f:.48f) : 0));
                row.Medal.localRotation=Quaternion.Euler(0,0,row.Rising ? lift*punch*24 : 0);
                for(int j=0;j<row.Stars.Length;j++)
                {
                    var star=row.Stars[j];
                    star.enabled=row.Rising && land>0 && land<1;
                    if(!star.enabled) continue;
                    float angle=j*2.4f+.35f;
                    float distance=(row.Crown?54:36)*(1-(1-land)*(1-land));
                    Vector2 axis=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                    star.rectTransform.anchoredPosition=new Vector2(18,18)+axis*(15+distance);
                    star.rectTransform.localScale=Vector3.one*(Mathf.Sin(land*Mathf.PI)*(j%2==0?1.25f:.78f));
                    star.rectTransform.localRotation=Quaternion.Euler(0,0,j*31+land*85);
                    star.color=row.Crown ? new Color32(255,216,61,255) :
                        i<3 ? new Color32(32,196,217,255) : new Color32(255,133,211,255);
                }
                if(land>=1) SettleRow(row,i);
            }
        }
    }
}