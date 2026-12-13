using System;
using ToyDash;
class Check {
 static void Test(bool pass,string label){if(!pass)throw new Exception(label);Console.WriteLine("PASS "+label);}
 static void Main(){
 var slow = new SheepRound();
 slow.TryStart(0);
 slow.Tick(30);
 Test(slow.Darkness==2000,"opening delay");
 slow.SetPaused(true); slow.Tick(60); slow.SetPaused(false);
 slow.Tick(33.3f);
 Test(slow.Side==Polarity.Catch && slow.Darkness==2000,"pause freezes drift and first switch waits");
 slow.Tick(.04f);
 Test(slow.Side==Polarity.Chase && slow.Darkness==2001,"first switch at 63.34s");
 slow.Tick(30);
 Test(slow.Darkness==2001,"switch resets delay");
 for(int i=0;i<3999;i++) slow.Tick(1f/60);
 Test(slow.Side==Polarity.Chase,"chase lasts until 96.67s");
 slow.Tick(1f/60);
 Test(slow.Side==Polarity.Catch && slow.Darkness==2000,"natural purification");
 slow.Tick(15); slow.ApplyExactAudiencePoints(480); slow.Tick(30);
 Test(slow.Side==Polarity.Chase && slow.Darkness==2480,"gift switches during delay and retains excess");
 slow.Tick(1);
 Test(slow.Darkness==2474,"drift resumes after gift switch");
 var bubble = new SheepProtectionBubble();
 bubble.AddGift();
 Test(bubble.ProtectionSeconds == 8 && bubble.Combo == 1 && bubble.FlightSeconds == 0, "bubble single starts eight seconds of protection");
 bubble.Tick(3);
 Test(bubble.Combo == 0 && bubble.ProtectionSeconds == 5, "bubble shrinks after three seconds and stays protective");
 bubble.Tick(5);
 Test(bubble.ProtectionSeconds == 0, "bubble protection expires");
 var bubbleQueue = new ToyGiftQueue();
 Test(bubbleQueue.Enqueue("safety_bubble", 19, "First", null) &&
     bubbleQueue.Enqueue("Magic Feather", 1, "Trigger", "https://example.com/avatar.png"), "bubble aliases route to one effect");
 bubbleQueue.DispatchNamed(19, (slot, name, avatar) => { if (slot == ToyGiftQueue.BubbleSlot) bubble.AddGift(); });
 Test(bubble.Combo == 19 && bubble.FlightSeconds == 0, "bubble 19 does not trigger flight");
 bubbleQueue.DispatchNamed(1, (slot, name, avatar) => {
     Test(slot == ToyGiftQueue.BubbleSlot && name == "Trigger" && avatar == "https://example.com/avatar.png", "bubble delivers sender and avatar");
     bubble.AddGift();
 });
 Test(bubble.Combo == 20 && bubble.FlightSeconds == 5, "bubble 20 triggers five seconds of zero gravity");
 bubble.Tick(1);
 bubble.AddGift();
 Test(bubble.FlightSeconds == 4 && bubble.ProtectionSeconds == 8, "same streak refreshes protection without retriggering flight");
 bubble.Tick(3);
 Test(bubble.Combo == 0 && bubble.FlightSeconds == 1, "combo reset does not end active flight");
 bubble.Tick(1);
 Test(bubble.FlightSeconds == 0, "bubble flight ends");
 for (int i = 0; i < 20; i++) bubble.AddGift();
 Test(bubble.FlightSeconds == 5, "new streak can trigger flight again");
 bubble.Reset();
 Test(bubble.Combo == 0 && bubble.ProtectionSeconds == 0 && bubble.FlightSeconds == 0, "new round clears bubble");
 var r=new SheepRound();r.TryStart(0);r.TryCatch();
 Test(r.Side==Polarity.Catch && r.Darkness==2000,"2000 starts catch");
 r.ApplyGift(Polarity.Chase,1);Test(r.Side==Polarity.Chase && r.Darkness==2001,"2001 immediate");
 r.ApplyGift(Polarity.Catch,1);Test(r.Side==Polarity.Catch && r.Darkness==2000 && r.Score==1,"2000 immediate return keeps score");
 r.ApplyExactAudiencePoints(-1);Test(r.Darkness==1999 && r.Side==Polarity.Catch,"1999 catch");
 r.ApplyExactAudiencePoints(1);Test(r.Darkness==2000 && r.Side==Polarity.Catch,"2000 from below");
 r.Force(Polarity.Chase);Test(r.King && r.Darkness==4000,"foot bypass");
 Test(r.TryTakeHit(5)&&r.Score==-4&&!r.TryTakeHit(),"king hit and immunity");
 r.Push(0,400);Test(r.King,"3600 stays");r.Push(0,1);Test(!r.King&&r.Enraged,"3599 exits");
 r.Push(0,399);Test(r.Enraged,"3200 rage");r.Push(0,1);Test(!r.Enraged,"3199 normal");
 r.Push(100000,0);Test(r.King&&r.Darkness==113199,"overflow");
 r.Force(Polarity.Catch);Test(!r.King&&r.Darkness==0,"hand bypass");
 r.Push(0,10000);Test(r.Darkness==-10000,"purify overflow");
 r.Force(Polarity.Catch);for(int i=0;i<10;i++)r.Push(1,0);Test(r.Darkness==11,"fraction retained");
 r.ChasePercent=100;r.Push(10,10);Test(r.Darkness==11,"1:1 tuning");
 var q=new ToyGiftQueue();int n=0;q.Enqueue("Owner Foot",1);q.Enqueue("Gift19",10);q.Dispatch(128,i=>{r.Force(i==19?Polarity.Chase:Polarity.Catch);n++;});
 Test(n==11&&q.Counts[19]==1&&q.Counts[18]==10&&!r.King,"foot x1 hand x10");
 string[] commands = { "SheepSlow", "star_boost", "pillow_cover", "owner_sneeze" };
 int[] slots = { 0, 1, 4, 10 };
 var actionGifts = new ToyGiftQueue();
 foreach (string command in commands)
     Test(actionGifts.Enqueue(command, 1) && actionGifts.Enqueue(command, 10), command + " x1 and x10 accepted");
 var actual = new int[ToyGiftQueue.Commands.Length];
 Test(actionGifts.Dispatch(32, slot => actual[slot]++) == 32, "action gifts: first dispatch budget");
 Test(actionGifts.Dispatch(32, slot => actual[slot]++) == 12, "action gifts: remaining dispatch");
 foreach (int slot in slots)
     Test(actual[slot] == 11 && actionGifts.Counts[slot] == 11, $"action gift {slot + 1:D2} dispatched exactly 11 times");
 var tornadoQueue = new ToyGiftQueue();
 foreach (string alias in new[]{"Tornado", "Gift11", "OwnerSneeze", "Airdrop"})
     Test(tornadoQueue.Enqueue(alias, 1), alias + " accepted as tornado");
 tornadoQueue.Dispatch(10, slot => Test(slot == 10, "tornado routes to action slot, not blacken wings"));
 tornadoQueue.Enqueue("Blacken Flock L", 1);
 tornadoQueue.Dispatch(10, slot => Test(slot == 16, "large blacken wings retain their own slot"));
 }
}
