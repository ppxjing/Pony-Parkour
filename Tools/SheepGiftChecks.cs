using System;
using ToyDash;

// Run from the project root with SheepRound, ToyGiftQueue and SheepProtectionBubble.
internal static class SheepGiftChecks
{
    private static void Test(bool pass, string label)
    {
        if (!pass) throw new Exception(label);
        Console.WriteLine("PASS " + label);
    }

    private static void Main(string[] args)
    {
        CheckCinematics();
        if (Array.IndexOf(args, "--cinematics-only") >= 0) return;
        Test(SheepRound.WildSheepCount == 300 && SheepRound.ChaseSheepCount == 100, "300 catch sheep, 100 chase sheep");
        var bubbleQueue = new ToyGiftQueue();
        Test(bubbleQueue.Enqueue("safety_bubble", 1, "First", null) &&
            bubbleQueue.Enqueue("Magic Feather", 10, "Trigger", "https://example.com/avatar.png"), "bubble aliases route to one effect");
        int batches = bubbleQueue.DispatchViewer(2, null, (count, name, avatar) => {
            if (name == "First")
                Test(count == 1 && SheepProtectionBubble.FlightDuration(count) == 4, "single bubble flies for four seconds");
            else
                Test(name == "Trigger" && avatar == "https://example.com/avatar.png" &&
                     count == SheepProtectionBubble.OceanThreshold && count == 10 &&
                     SheepProtectionBubble.FlightDuration(count) == 10, "ten bubbles unlock ten seconds of ocean");
        });
        Test(batches == 2, "both bubble batches dispatched");
        Test(SheepProtectionBubble.FlightDuration(9) == 4 && SheepProtectionBubble.FlightDuration(49) == 10 &&
             SheepProtectionBubble.FlightDuration(50) == 10, "bubble tier boundaries");
    }

    private static void CheckCinematics()
    {
        var shows = new ToyGiftQueue();
        foreach (var (command, file) in new[]{("Purify Flock L","PurifyL.mp4"), ("Darken L","DarkenL.mp4"),
                ("Blacken Flock L","DarkenL.mp4"), ("Owner Foot","OwnerFoot.mp4"), ("WakeOwner","WakeOwner.mp4"),
                ("Creator Descends","Creator.mp4"), ("造物主降临","Creator.mp4")})
        {
            Test(shows.Enqueue(command, 1) && shows.Dispatch(1, null) == 1 &&
                ToyGiftQueue.CinematicFile(shows.LastAcceptedSlot) == file &&
                System.IO.File.Exists("Assets/StreamingAssets/" + file) &&
                ToyGiftQueue.ChannelOf(shows.LastAcceptedSlot) == ToyGiftQueue.Channel.Cinema, command + " plays " + file);
        }
        foreach (int slot in new[]{5,6,11,12})
            Test(ToyGiftQueue.CinematicFile(slot) == null, "small and medium pushes skip fullscreen " + slot);
    }
}
