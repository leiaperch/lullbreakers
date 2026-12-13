// Généré depuis proto/src/ui/storyScenes.data.js (docs/scenes-histoires.md) : ne pas éditer à la main.
using System.Collections.Generic;

namespace Lullbreakers.Game
{
    public static partial class StoryScenes
    {
        private static readonly Dictionary<string, SceneData[]> Data = new Dictionary<string, SceneData[]>
        {
            ["rasp"] = new[]
            {
                new SceneData
                {
                    Panels = new[]
                    {
                        new ScenePanel { Number = 1, Bubbles = new[]
                        {
                            new SceneBubble { Who = "Nightjar", Line = "...anybody still on this... it's Nightjar, it's... they came this morning, they took the whole..." },
                            new SceneBubble { Who = "Rasp", Line = "Jar? Jar, hey, it's me. Keep talking, you're breaking up, just keep talking." },
                            new SceneBubble { Who = "Nightjar", Line = "Oh, for... of course it's you. Who else still has a set on this stupid frequency." },
                        } },
                        new ScenePanel { Number = 2, Bubbles = new[]
                        {
                            new SceneBubble { Who = "Rasp", Line = "Are you okay? Did they get the tower, or just the studio?" },
                            new SceneBubble { Who = "Nightjar", Line = "Everything. There's a guy in a headset rewiring the place, he's been at it since noon." },
                            new SceneBubble { Who = "Nightjar", Line = "Don't come, okay? I mean it. There's nothing here anymore." },
                        } },
                        new ScenePanel { Number = 3, Bubbles = new[]
                        {
                            new SceneBubble { Who = "Rasp", Line = "You're there. So... yeah, no. Two days out, maybe less if this idiot stops chasing every lizard he sees." },
                            new SceneBubble { Who = "Nightjar", Line = "You've never once listened to me, have you?" },
                        } },
                    },
                    Choices = new[]
                    {
                        new SceneChoice { Line = "Okay. I'm not touching the dial.", Effect = "card" },
                        new SceneChoice { Line = "Gravy, bed. We're up before the sun.", Effect = "heal" },
                    },
                },
                new SceneData
                {
                    Panels = new[]
                    {
                        new ScenePanel { Number = 1, Bubbles = new[]
                        {
                            new SceneBubble { Who = "Rasp", Line = "Hey, Jar. Nice window. You never let me have a window." },
                            new SceneBubble { Who = "Nightjar", Line = "What did I say?? What did I say on the radio, kid? And you brought the dog." },
                            new SceneBubble { Who = "Rasp", Line = "Course I brought the dog. Did they hurt you?" },
                        } },
                        new ScenePanel { Number = 2, Bubbles = new[]
                        {
                            new SceneBubble { Who = "The Sound Engineer", Line = "Citizen, please step away from the glass. This frequency has been licensed to the city as of this morning." },
                            new SceneBubble { Who = "Rasp", Line = "She built that frequency out of a fridge and a car battery. Go on, license the fridge, idiot." },
                            new SceneBubble { Who = "The Sound Engineer", Line = "Everything in this room has been cleaned and approved." },
                        } },
                        new ScenePanel { Number = 3, Bubbles = new[]
                        {
                            new SceneBubble { Who = "Nightjar", Line = "His board's maxed, kid." },
                            new SceneBubble { Who = "Rasp", Line = "Huh. Okay. Cover your ears, Jar, this is gonna be ugly." },
                        } },
                    },
                    Choices = new[]
                    {
                        new SceneChoice { Line = "Getting you out first.", Effect = "heal" },
                        new SceneChoice { Line = "Board first. Then you.", Effect = "rare" },
                    },
                },
            },
            ["keena"] = new[]
            {
                new SceneData
                {
                    Panels = new[]
                    {
                        new ScenePanel { Number = 1, Bubbles = new[]
                        {
                            new SceneBubble { Who = "Sorrel", Line = "Evening. I came straight from the city, I haven't even washed. There's something you should hear." },
                            new SceneBubble { Who = "Keena", Line = "Sit down first. Here, take the blanket. Is it the guard?" },
                            new SceneBubble { Who = "Sorrel", Line = "No, it's... there's someone singing at funerals. Three this month, and it's always the same hymn. Yours." },
                        } },
                        new ScenePanel { Number = 2, Bubbles = new[]
                        {
                            new SceneBubble { Who = "Keena", Line = "It can't be mine. I made that up at the grave, and the only people there were the guard." },
                            new SceneBubble { Who = "Nuala", Line = "You had your eyes shut the whole time, love. You always sing with your eyes shut." },
                            new SceneBubble { Who = "Sorrel", Line = "She's careful, whoever she is. Sings from behind the wall and she's gone before they lower the box." },
                        } },
                        new ScenePanel { Number = 3, Bubbles = new[]
                        {
                            new SceneBubble { Who = "Keena", Line = "They'll hear her eventually. And she won't have a Sorrel waiting outside the gate, will she." },
                            new SceneBubble { Who = "Sorrel", Line = "So we get to her first. What do you want to do tonight?" },
                        } },
                    },
                    Choices = new[]
                    {
                        new SceneChoice { Line = "Sing it back at the city, like always", Effect = "card" },
                        new SceneChoice { Line = "Put the fire out. We walk at night from now on.", Effect = "heal" },
                    },
                },
                new SceneData
                {
                    Panels = new[]
                    {
                        new ScenePanel { Number = 1, Bubbles = new[]
                        {
                            new SceneBubble { Who = "The Exhumer", Line = "What is that? You don't have a permit!" },
                            new SceneBubble { Who = "Keena", Line = "That's the last thing those people heard. Put it back on the cross." },
                        } },
                        new ScenePanel { Number = 2, Bubbles = new[]
                        {
                            new SceneBubble { Who = "The girl", Line = "It's you, isn't it? The one they threw out." },
                            new SceneBubble { Who = "Keena", Line = "How long have you been out here by yourself?" },
                            new SceneBubble { Who = "The girl", Line = "Since they crossed out my name. I didn't know where else to go. The graves were... I don't know. Quiet." },
                        } },
                        new ScenePanel { Number = 3, Bubbles = new[]
                        {
                            new SceneBubble { Who = "The Exhumer", Line = "Two singers and one shovel. The registry's going to love me." },
                            new SceneBubble { Who = "Keena", Line = "Stay behind that rock. When I nod, you come in." },
                            new SceneBubble { Who = "The girl", Line = "Hum... yeah?" },
                        } },
                    },
                    Choices = new[]
                    {
                        new SceneChoice { Line = "Trust me, it's going to be okay", Effect = "rare" },
                        new SceneChoice { Line = "Just keep your head down till it's done.", Effect = "heal" },
                    },
                },
            },
            ["lathe"] = new[]
            {
                new SceneData
                {
                    Panels = new[]
                    {
                        new ScenePanel { Number = 1, Bubbles = new[]
                        {
                            new SceneBubble { Who = "Dorsey", Line = "Lathe. I need to tell you something." },
                            new SceneBubble { Who = "Lathe", Line = "Say it." },
                            new SceneBubble { Who = "Dorsey", Line = "Your old line. Press nine. They've got a kid on it." },
                        } },
                        new ScenePanel { Number = 2, Bubbles = new[]
                        {
                            new SceneBubble { Who = "Lathe", Line = "Press nine jams. It took two fingers off Pell." },
                            new SceneBubble { Who = "Dorsey", Line = "He's eleven. Coby. I signed his card before I ran." },
                        } },
                        new ScenePanel { Number = 3, Bubbles = new[]
                        {
                            new SceneBubble { Who = "Fen", Line = "So we're going back. Fine." },
                            new SceneBubble { Who = "Lathe", Line = "The old man counted shifts for a month before he got me out." },
                            new SceneBubble { Who = "Fen", Line = "Your metronome's dragging, by the way." },
                        } },
                    },
                    Choices = new[]
                    {
                        new SceneChoice { Line = "Fix it tonight. I need it in there.", Effect = "card" },
                        new SceneChoice { Line = "Leave it. Next shift change, we go.", Effect = "gold" },
                    },
                },
                new SceneData
                {
                    Panels = new[]
                    {
                        new ScenePanel { Number = 1, Bubbles = new[]
                        {
                            new SceneBubble { Who = "The Smelter", Line = "Clocking in late, Lathe?" },
                            new SceneBubble { Who = "Lathe", Line = "I'm here for the kid on press nine." },
                        } },
                        new ScenePanel { Number = 2, Bubbles = new[]
                        {
                            new SceneBubble { Who = "Coby", Line = "Mister, don't stop it, please... they'll dock the whole floor." },
                            new SceneBubble { Who = "Lathe", Line = "I know. Off the belt, Coby. Go to Fen." },
                            new SceneBubble { Who = "Fen", Line = "Over here, kid." },
                        } },
                        new ScenePanel { Number = 3, Bubbles = new[]
                        {
                            new SceneBubble { Who = "The Smelter", Line = "Everything that comes through my door goes out as ingots." },
                            new SceneBubble { Who = "Lathe", Line = "Then you'll have to stop the line." },
                        } },
                    },
                    Choices = new[]
                    {
                        new SceneChoice { Line = "Coby out the side door first.", Effect = "heal" },
                        new SceneChoice { Line = "Jam the line so it can't restart.", Effect = "rare" },
                    },
                },
            },
            ["bodge"] = new[]
            {
                new SceneData
                {
                    Panels = new[]
                    {
                        new ScenePanel { Number = 1, Bubbles = new[]
                        {
                            new SceneBubble { Who = "Rattle", Line = "Bodge! There's a paper on the crane. It says \"Clearance.\"" },
                            new SceneBubble { Who = "Bodge", Line = "Clearance of what, the crane?" },
                            new SceneBubble { Who = "Rattle", Line = "Of everything! The cars, the bus, all of it. Thursday." },
                        } },
                        new ScenePanel { Number = 2, Bubbles = new[]
                        {
                            new SceneBubble { Who = "Bodge", Line = "Thursday? All my instruments are in that bus." },
                            new SceneBubble { Who = "Bodge", Line = "The car-door bass isn't even strung yet." },
                        } },
                        new ScenePanel { Number = 3, Bubbles = new[]
                        {
                            new SceneBubble { Who = "Old Gasket", Line = "Forty years, nobody wanted this heap." },
                            new SceneBubble { Who = "Old Gasket", Line = "If they want it now, it's for something else." },
                            new SceneBubble { Who = "Rattle", Line = "So what do we do?" },
                        } },
                    },
                    Choices = new[]
                    {
                        new SceneChoice { Line = "Get your bucket. We play them out of here.", Effect = "card" },
                        new SceneChoice { Line = "Strip what we can carry, flog the rest.", Effect = "gold" },
                    },
                },
                new SceneData
                {
                    Panels = new[]
                    {
                        new ScenePanel { Number = 1, Bubbles = new[]
                        {
                            new SceneBubble { Who = "The Repo Man", Line = "Afternoon. This bus is city property as of Thursday." },
                            new SceneBubble { Who = "Bodge", Line = "It's Wednesday, mate. Come back tomorrow." },
                        } },
                        new ScenePanel { Number = 2, Bubbles = new[]
                        {
                            new SceneBubble { Who = "The Repo Man", Line = "Please step away from the vehicle." },
                            new SceneBubble { Who = "Bodge", Line = "I built all of it out of your rubbish." },
                        } },
                        new ScenePanel { Number = 3, Bubbles = new[]
                        {
                            new SceneBubble { Who = "Rattle", Line = "Bodge, the bass is on the truck!" },
                            new SceneBubble { Who = "Bodge", Line = "No it's not. Rattle, keep hitting that bucket." },
                        } },
                    },
                    Choices = new[]
                    {
                        new SceneChoice { Line = "Everything up on the roof with Rattle.", Effect = "heal" },
                        new SceneChoice { Line = "Straight for the truck.", Effect = "rare" },
                    },
                },
            },
            ["rally"] = new[]
            {
                new SceneData
                {
                    Panels = new[]
                    {
                        new ScenePanel { Number = 1, Bubbles = new[]
                        {
                            new SceneBubble { Who = "Hollis", Line = "Ninth Company's on the Lantern show tomorrow night." },
                            new SceneBubble { Who = "Rally", Line = "Ninth. Huh. My old unit." },
                        } },
                        new ScenePanel { Number = 2, Bubbles = new[]
                        {
                            new SceneBubble { Who = "Hollis", Line = "Your old sergeant asked for it himself." },
                            new SceneBubble { Who = "Rally", Line = "So he's coming for me." },
                        } },
                        new ScenePanel { Number = 3, Bubbles = new[]
                        {
                            new SceneBubble { Who = "Tamsin", Line = "We could just... not play?" },
                            new SceneBubble { Who = "Rally", Line = "We play. I'll be at the front." },
                            new SceneBubble { Who = "Tamsin", Line = "Then I'm next to you." },
                        } },
                    },
                    Choices = new[]
                    {
                        new SceneChoice { Line = "Hollis, walk me through their drills.", Effect = "card" },
                        new SceneChoice { Line = "Everyone get some sleep, tomorrow's long.", Effect = "heal" },
                    },
                },
                new SceneData
                {
                    Panels = new[]
                    {
                        new ScenePanel { Number = 1, Bubbles = new[]
                        {
                            new SceneBubble { Who = "The sergeant", Line = "Rally. You look smaller without a shield." },
                            new SceneBubble { Who = "Rally", Line = "Evening, Sergeant." },
                        } },
                        new ScenePanel { Number = 2, Bubbles = new[]
                        {
                            new SceneBubble { Who = "Young guard", Line = "Sir, that's... she pulled me up in a pit once." },
                            new SceneBubble { Who = "Rally", Line = "How's the wrist?" },
                            new SceneBubble { Who = "Young guard", Line = "It's, uh... fine. Thanks." },
                        } },
                        new ScenePanel { Number = 3, Bubbles = new[]
                        {
                            new SceneBubble { Who = "The sergeant", Line = "Visor down, Pryce! Shields up!" },
                            new SceneBubble { Who = "Rally", Line = "Put them down for one song, Ninth." },
                        } },
                    },
                    Choices = new[]
                    {
                        new SceneChoice { Line = "Keep talking to the kid.", Effect = "heal" },
                        new SceneChoice { Line = "Push through the middle.", Effect = "rare" },
                    },
                },
            },
            ["mend"] = new[]
            {
                new SceneData
                {
                    Panels = new[]
                    {
                        new ScenePanel { Number = 1, Bubbles = new[]
                        {
                            new SceneBubble { Who = "Brask", Line = "Mend. Sit down. It's about the camp they raided." },
                            new SceneBubble { Who = "Mend", Line = "You never talk about that camp." },
                            new SceneBubble { Who = "Brask", Line = "There's a trader at the truce market who was there that night. I've known a while." },
                        } },
                        new ScenePanel { Number = 2, Bubbles = new[]
                        {
                            new SceneBubble { Who = "Mend", Line = "How long's a while, Brask?" },
                            new SceneBubble { Who = "Brask", Line = "Long enough. I thought you'd... go." },
                        } },
                        new ScenePanel { Number = 3, Bubbles = new[]
                        {
                            new SceneBubble { Who = "Ottilie", Line = "You don't have to go." },
                            new SceneBubble { Who = "Mend", Line = "I want to know whose I was. Just once." },
                            new SceneBubble { Who = "Ottilie", Line = "Okay. Then I'm coming." },
                        } },
                    },
                    Choices = new[]
                    {
                        new SceneChoice { Line = "Tell me everything you know about her.", Effect = "card" },
                        new SceneChoice { Line = "Let's rest. First light.", Effect = "heal" },
                    },
                },
                new SceneData
                {
                    Panels = new[]
                    {
                        new ScenePanel { Number = 1, Bubbles = new[]
                        {
                            new SceneBubble { Who = "The Mediator", Line = "Welcome, Mend. The city only asks for a little quiet." },
                            new SceneBubble { Who = "Mend", Line = "I'm not here for you." },
                        } },
                        new ScenePanel { Number = 2, Bubbles = new[]
                        {
                            new SceneBubble { Who = "Old trader", Line = "I know who you are. I carried you out under my coat." },
                            new SceneBubble { Who = "Mend", Line = "Did you know my parents?" },
                            new SceneBubble { Who = "Old trader", Line = "Your mother sang. That's... all I've got, love." },
                        } },
                        new ScenePanel { Number = 3, Bubbles = new[]
                        {
                            new SceneBubble { Who = "The Mediator", Line = "Let's keep it civil, shall we?" },
                            new SceneBubble { Who = "Mend", Line = "Back up. I'm talking to her." },
                        } },
                    },
                    Choices = new[]
                    {
                        new SceneChoice { Line = "Sit with her a bit first.", Effect = "heal" },
                        new SceneChoice { Line = "Break his deal in front of everyone.", Effect = "rare" },
                    },
                },
            },
            ["fray"] = new[]
            {
                new SceneData
                {
                    Panels = new[]
                    {
                        new ScenePanel { Number = 1, Bubbles = new[]
                        {
                            new SceneBubble { Who = "Moth", Line = "Took this at Happy Plaza yesterday." },
                            new SceneBubble { Who = "Fray", Line = "Yeah, that's her. That's Dad's smile." },
                        } },
                        new ScenePanel { Number = 2, Bubbles = new[]
                        {
                            new SceneBubble { Who = "Moth", Line = "She's on the welcome desk. Twelve-hour shifts." },
                            new SceneBubble { Who = "Fray", Line = "She's sixteen. Who... no, I know who." },
                        } },
                        new ScenePanel { Number = 3, Bubbles = new[]
                        {
                            new SceneBubble { Who = "Kit", Line = "(two taps on her knee, not a word)" },
                            new SceneBubble { Who = "Fray", Line = "Yeah, Kit. I know. I left her there." },
                            new SceneBubble { Who = "Moth", Line = "I've got the service corridors mapped." },
                        } },
                    },
                    Choices = new[]
                    {
                        new SceneChoice { Line = "Show me the corridors.", Effect = "card" },
                        new SceneChoice { Line = "Vending machines first. I'm starving.", Effect = "gold" },
                    },
                },
                new SceneData
                {
                    Panels = new[]
                    {
                        new ScenePanel { Number = 1, Bubbles = new[]
                        {
                            new SceneBubble { Who = "The Mascot", Line = "WELCOME TO HAPPY PLAZA! EVERYBODY SMILE! SMILING IS FREE!" },
                        } },
                        new ScenePanel { Number = 2, Bubbles = new[]
                        {
                            new SceneBubble { Who = "His sister", Line = "What are you doing here? They'll take it out of my pay." },
                            new SceneBubble { Who = "Fray", Line = "Hey. You don't have to do the face with me." },
                            new SceneBubble { Who = "His sister", Line = "I can't turn it off." },
                        } },
                        new ScenePanel { Number = 3, Bubbles = new[]
                        {
                            new SceneBubble { Who = "Fray", Line = "Then cry. I'll make the scene." },
                            new SceneBubble { Who = "The Mascot", Line = "FROWN AT THE WELCOME DESK! SECURITY!" },
                        } },
                    },
                    Choices = new[]
                    {
                        new SceneChoice { Line = "I'm staying right here.", Effect = "heal" },
                        new SceneChoice { Line = "Stay put. I'm going for the mascot.", Effect = "rare" },
                    },
                },
            },
            ["tarry"] = new[]
            {
                new SceneData
                {
                    Panels = new[]
                    {
                        new ScenePanel { Number = 1, Bubbles = new[]
                        {
                            new SceneBubble { Who = "Ebbe", Line = "Tarry. Put the cans on. Somebody's knocking on a pipe." },
                            new SceneBubble { Who = "Tarry", Line = "Three short, three long... he's calling for help." },
                        } },
                        new ScenePanel { Number = 2, Bubbles = new[]
                        {
                            new SceneBubble { Who = "Ebbe", Line = "Block Seven. That was yours, wasn't it?" },
                            new SceneBubble { Who = "Tarry", Line = "Fourth floor." },
                        } },
                        new ScenePanel { Number = 3, Bubbles = new[]
                        {
                            new SceneBubble { Who = "Wenna", Line = "How long d'you think he's been at it?" },
                            new SceneBubble { Who = "Tarry", Line = "Too long. I used to do the same." },
                            new SceneBubble { Who = "Ebbe", Line = "He'll give up soon." },
                        } },
                    },
                    Choices = new[]
                    {
                        new SceneChoice { Line = "Let me listen to him a bit longer.", Effect = "card" },
                        new SceneChoice { Line = "Couple hours' sleep, then we go.", Effect = "heal" },
                    },
                },
                new SceneData
                {
                    Panels = new[]
                    {
                        new ScenePanel { Number = 1, Bubbles = new[]
                        {
                            new SceneBubble { Who = "The Curfew Warden", Line = "Lights out, Tarry." },
                            new SceneBubble { Who = "Tarry", Line = "Hello, Warden." },
                        } },
                        new ScenePanel { Number = 2, Bubbles = new[]
                        {
                            new SceneBubble { Who = "Voice from Block Seven", Line = "Is someone down there? Please... say something." },
                            new SceneBubble { Who = "Tarry", Line = "I'm here. Keep knocking." },
                            new SceneBubble { Who = "Voice from Block Seven", Line = "I thought I was the only one awake." },
                        } },
                        new ScenePanel { Number = 3, Bubbles = new[]
                        {
                            new SceneBubble { Who = "The Curfew Warden", Line = "No one in my district is awake." },
                            new SceneBubble { Who = "Tarry", Line = "Then go tell him yourself." },
                        } },
                    },
                    Choices = new[]
                    {
                        new SceneChoice { Line = "Get him down to the street first.", Effect = "heal" },
                        new SceneChoice { Line = "Wake the whole block up.", Effect = "rare" },
                    },
                },
            },
            ["crank"] = new[]
            {
                new SceneData
                {
                    Panels = new[]
                    {
                        new ScenePanel { Number = 1, Bubbles = new[]
                        {
                            new SceneBubble { Who = "Hobb", Line = "Parade's Sunday, main avenue. Look at the floats." },
                            new SceneBubble { Who = "Crank", Line = "Sirens on every float?" },
                        } },
                        new ScenePanel { Number = 2, Bubbles = new[]
                        {
                            new SceneBubble { Who = "Hobb", Line = "Every float. And you're smiling. I don't like it." },
                            new SceneBubble { Who = "Crank", Line = "Just once, I want to do it in broad daylight." },
                        } },
                        new ScenePanel { Number = 3, Bubbles = new[]
                        {
                            new SceneBubble { Who = "Nib", Line = "Can I come? I can carry sirens!" },
                            new SceneBubble { Who = "Crank", Line = "Small ones. You stay behind Hobb." },
                            new SceneBubble { Who = "Hobb", Line = "And I'm driving." },
                        } },
                    },
                    Choices = new[]
                    {
                        new SceneChoice { Line = "Show me the route again.", Effect = "card" },
                        new SceneChoice { Line = "Strip a van first.", Effect = "gold" },
                    },
                },
                new SceneData
                {
                    Panels = new[]
                    {
                        new ScenePanel { Number = 1, Bubbles = new[]
                        {
                            new SceneBubble { Who = "The Parade Marshal", Line = "Citizens, please enjoy the scheduled joy." },
                            new SceneBubble { Who = "Crank", Line = "Nice sirens. Bad wiring." },
                        } },
                        new ScenePanel { Number = 2, Bubbles = new[]
                        {
                            new SceneBubble { Who = "Nib", Line = "Crank, look! They're watching you!" },
                            new SceneBubble { Who = "Crank", Line = "Let 'em." },
                            new SceneBubble { Who = "Hobb", Line = "Some of them are cheering, Crank." },
                        } },
                        new ScenePanel { Number = 3, Bubbles = new[]
                        {
                            new SceneBubble { Who = "The Parade Marshal", Line = "Remove that man. He is not on the programme." },
                            new SceneBubble { Who = "Crank", Line = "I'm never on the programme." },
                        } },
                    },
                    Choices = new[]
                    {
                        new SceneChoice { Line = "Give 'em a wave first.", Effect = "heal" },
                        new SceneChoice { Line = "Pull the first siren off the lead float.", Effect = "rare" },
                    },
                },
            },
            ["pager"] = new[]
            {
                new SceneData
                {
                    Panels = new[]
                    {
                        new ScenePanel { Number = 1, Bubbles = new[]
                        {
                            new SceneBubble { Who = "Lag", Line = "Pager, c'mere! They forgot to blur the cell numbers!" },
                            new SceneBubble { Who = "Pager", Line = "Pause it. Who's in C-12?" },
                        } },
                        new ScenePanel { Number = 2, Bubbles = new[]
                        {
                            new SceneBubble { Who = "Shunt", Line = "C-12... that's Marta." },
                            new SceneBubble { Who = "Pager", Line = "Marta. She taught me to solder." },
                        } },
                        new ScenePanel { Number = 3, Bubbles = new[]
                        {
                            new SceneBubble { Who = "Lag", Line = "Is that good?" },
                            new SceneBubble { Who = "Pager", Line = "It's good. Bit scary, but good." },
                            new SceneBubble { Who = "Shunt", Line = "I'll need the rack to map the jammers." },
                        } },
                    },
                    Choices = new[]
                    {
                        new SceneChoice { Line = "Take the rack. Map the jammers.", Effect = "card" },
                        new SceneChoice { Line = "Nope, the rack charges tonight. We go tomorrow.", Effect = "heal" },
                    },
                },
                new SceneData
                {
                    Panels = new[]
                    {
                        new ScenePanel { Number = 1, Bubbles = new[]
                        {
                            new SceneBubble { Who = "The Jammer", Line = "Frequency closed. Frequency closed." },
                            new SceneBubble { Who = "Pager", Line = "Not all of them." },
                        } },
                        new ScenePanel { Number = 2, Bubbles = new[]
                        {
                            new SceneBubble { Who = "Marta", Line = "Is that you, kiddo? You sound taller." },
                            new SceneBubble { Who = "Pager", Line = "Hi, Marta. I'm getting you out." },
                            new SceneBubble { Who = "Marta", Line = "Third antenna on his left. It runs the locks." },
                        } },
                        new ScenePanel { Number = 3, Bubbles = new[]
                        {
                            new SceneBubble { Who = "The Jammer", Line = "Nothing transmits in here." },
                            new SceneBubble { Who = "Pager", Line = "She just did." },
                        } },
                    },
                    Choices = new[]
                    {
                        new SceneChoice { Line = "Her cell first.", Effect = "heal" },
                        new SceneChoice { Line = "Go for the antennas.", Effect = "rare" },
                    },
                },
            },
            ["silt"] = new[]
            {
                new SceneData
                {
                    Panels = new[]
                    {
                        new ScenePanel { Number = 1, Bubbles = new[]
                        {
                            new SceneBubble { Who = "Reed", Line = "Don't move." },
                            new SceneBubble { Who = "Silt", Line = "Relax... I'm sitting on a bucket." },
                        } },
                        new ScenePanel { Number = 2, Bubbles = new[]
                        {
                            new SceneBubble { Who = "Reed", Line = "You trained me." },
                            new SceneBubble { Who = "Silt", Line = "Badly, looks like." },
                        } },
                        new ScenePanel { Number = 3, Bubbles = new[]
                        {
                            new SceneBubble { Who = "Reed", Line = "They'll throw me out." },
                            new SceneBubble { Who = "Silt", Line = "They threw me out too. The fishing's better." },
                        } },
                    },
                    Choices = new[]
                    {
                        new SceneChoice { Line = "Keep the keys, kid. Just look away.", Effect = "heal" },
                        new SceneChoice { Line = "Come with me, then.", Effect = "card" },
                    },
                },
                new SceneData
                {
                    Panels = new[]
                    {
                        new ScenePanel { Number = 1, Bubbles = new[]
                        {
                            new SceneBubble { Who = "The Drill Instructor", Line = "You're late, Silt." },
                            new SceneBubble { Who = "Silt", Line = "I'm always late. You used to love that." },
                        } },
                        new ScenePanel { Number = 2, Bubbles = new[]
                        {
                            new SceneBubble { Who = "The Drill Instructor", Line = "Thirty seconds to get back in line." },
                            new SceneBubble { Who = "Silt", Line = "Take your time... I'll wait." },
                        } },
                        new ScenePanel { Number = 3, Bubbles = new[]
                        {
                            new SceneBubble { Who = "The Drill Instructor", Line = "Your camp falls with or without you." },
                            new SceneBubble { Who = "Silt", Line = "Probably. Not tonight, though." },
                        } },
                    },
                    Choices = new[]
                    {
                        new SceneChoice { Line = "Open the gate and nobody gets muddy.", Effect = "heal" },
                        new SceneChoice { Line = "Line up, then. Let's see who sinks first.", Effect = "rare" },
                    },
                },
            },
        };
    }
}
