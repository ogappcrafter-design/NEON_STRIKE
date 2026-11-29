// Assets/NeonStrike/Scripts/UI/FitTestData.cs
// WHO ARE YOU? The Fit Test. 15 questions, weighted personality tags, 50 operatives.
// Every answer deposits points into tags; every operative has a tag profile;
// the best match is the highest dot product (same engine as the original test).
using System.Collections.Generic;

public static class FitTestData
{
    public struct Tag { public string key; public int weight; public Tag(string k, int w) { key = k; weight = w; } }
    public class Option { public string text; public Tag[] tags; }
    public class Question { public string q, sub; public Option[] options; }
    public class Operative { public string name, tagline, lane, role, faction, stage, color, desc; public Tag[] tags; }

    static Tag T(string k, int w) => new Tag(k, w);

    public static readonly Question[] Questions =
    {
        new Question { q = "Someone you love is in danger. What happens inside you first?", sub = "Be honest — not what you think the right answer is.", options = new[]
        {
            new Option { text = "I'm already moving. I'll figure out the plan while I'm running.", tags = new[]{T("grief_fuel",2),T("guardian_family",2),T("chaos",1),T("survivor",1)} },
            new Option { text = "I stop. Assess. Then I move fast — with a plan that works.", tags = new[]{T("planner",2),T("protector",2),T("intellectual",1),T("endurance",1)} },
            new Option { text = "I find who's responsible first. Then I handle it.", tags = new[]{T("revenge",3),T("documentation",1),T("planner",1),T("grief_fuel",1)} },
            new Option { text = "I've been preparing for this. I was ready before it happened.", tags = new[]{T("planner",3),T("builder",1),T("grief_fuel",1),T("intellectual",1)} },
        }},
        new Question { q = "Your honest relationship with chaos:", sub = "Not what you wish it was. What it actually is.", options = new[]
        {
            new Option { text = "I AM the chaos. Delightedly. That's not a problem — that's a feature.", tags = new[]{T("chaos",3),T("performer",1),T("small_but_dangerous",1),T("survivor",1)} },
            new Option { text = "I use it like a tool. Chaos clears the room of weak strategies.", tags = new[]{T("planner",2),T("intellectual",1),T("lone_wolf",2),T("corrupted_accepted",1)} },
            new Option { text = "I find the pattern inside it. There's always a pattern if you look right.", tags = new[]{T("intellectual",3),T("planner",2),T("documentation",1)} },
            new Option { text = "I outlast it. I've outlasted everything else so far.", tags = new[]{T("endurance",3),T("survivor",2),T("faith",1),T("grief_silent",1)} },
        }},
        new Question { q = "Something was taken from you that can't be returned. You:", sub = "Not what you should do. What you actually do.", options = new[]
        {
            new Option { text = "Let it become fuel. That loss has a body count now.", tags = new[]{T("grief_fuel",3),T("grief_loud",2),T("revenge",2),T("survivor",1)} },
            new Option { text = "Build something from the wreckage. It has to mean something.", tags = new[]{T("builder",3),T("love_practical",1),T("endurance",2),T("grief_silent",1)} },
            new Option { text = "Keep moving. Stopping is how you lose everything else too.", tags = new[]{T("survivor",3),T("endurance",2),T("grief_silent",2)} },
            new Option { text = "Document it. Catalog it. The only control I have is keeping the record.", tags = new[]{T("documentation",3),T("intellectual",2),T("grief_silent",2),T("planner",1)} },
        }},
        new Question { q = "People who meet you for the first time usually think you're:", sub = "Their first read — before they know better.", options = new[]
        {
            new Option { text = "Harmless. Small. Possibly adorable. They figure it out later.", tags = new[]{T("small_but_dangerous",3),T("gentle",2),T("survivor",1),T("unknown_variable",1)} },
            new Option { text = "Intimidating. They're not always sure why, but they know.", tags = new[]{T("endurance",2),T("corrupted_accepted",1),T("lone_wolf",2),T("grief_fuel",1)} },
            new Option { text = "Unreadable. Nobody has a complete file on me and I intend to keep it that way.", tags = new[]{T("lone_wolf",3),T("unknown_variable",3),T("planner",1),T("grief_silent",1)} },
            new Option { text = "Magnetic. They can't look away. I've learned to use that.", tags = new[]{T("performer",3),T("grief_loud",1),T("corrupted_accepted",1),T("chaos",1)} },
        }},
        new Question { q = "Your real relationship with power:", sub = "The one you wouldn't put in a speech.", options = new[]
        {
            new Option { text = "I accepted what it made me and I mastered it. It is mine now.", tags = new[]{T("corrupted_accepted",3),T("intellectual",2),T("planner",2),T("lone_wolf",1)} },
            new Option { text = "Every bit of it goes to the people around me. That's the only point.", tags = new[]{T("protector",3),T("love_practical",2),T("gentle",2),T("guardian_family",1)} },
            new Option { text = "I'm building toward one specific use for it. After that — I don't know.", tags = new[]{T("builder",3),T("planner",2),T("revenge",2),T("grief_fuel",1)} },
            new Option { text = "It changed me and I am still in there, fighting it from the inside.", tags = new[]{T("corrupted_fighting",3),T("grief_silent",2),T("endurance",2),T("survivor",1)} },
        }},
        new Question { q = "At your absolute lowest, you:", sub = "Not who you want to be. Who you actually become.", options = new[]
        {
            new Option { text = "Go quieter. The anger moves somewhere deep and doesn't leave.", tags = new[]{T("grief_silent",3),T("endurance",2),T("corrupted_fighting",1),T("lone_wolf",1)} },
            new Option { text = "Keep moving. Thinking while standing still is the same as dying.", tags = new[]{T("survivor",3),T("chaos",1),T("endurance",2),T("small_but_dangerous",1)} },
            new Option { text = "Make something. Music, food, a machine — had to make something.", tags = new[]{T("builder",3),T("performer",2),T("grief_fuel",1),T("love_presence",1)} },
            new Option { text = "Get more dangerous. The low point is when I'm worst for everyone else.", tags = new[]{T("corrupted_accepted",2),T("grief_loud",2),T("survivor",2),T("endurance",1)} },
        }},
        new Question { q = "The people who know you well would describe you as:", sub = "The one thing they'd all agree on.", options = new[]
        {
            new Option { text = "The one who shows up. Every single time, without being asked.", tags = new[]{T("protector",3),T("love_presence",3),T("endurance",2),T("guardian_family",1)} },
            new Option { text = "The one nobody can predict. They've stopped trying.", tags = new[]{T("chaos",3),T("unknown_variable",2),T("lone_wolf",1),T("small_but_dangerous",1)} },
            new Option { text = "The one you do not cross. Not if you're smart.", tags = new[]{T("small_but_dangerous",3),T("endurance",2),T("corrupted_fighting",1),T("grief_loud",1)} },
            new Option { text = "The one who already knows things nobody else knows yet.", tags = new[]{T("intellectual",3),T("documentation",2),T("planner",2),T("lone_wolf",1)} },
        }},
        new Question { q = "You discover you have power others don't. Your first move:", sub = "The instinct before the second thought.", options = new[]
        {
            new Option { text = "Learn to master it completely before anyone finds out I have it.", tags = new[]{T("corrupted_accepted",3),T("intellectual",2),T("planner",2),T("lone_wolf",1)} },
            new Option { text = "Figure out how to use it to protect the people I care about.", tags = new[]{T("protector",3),T("love_practical",2),T("guardian_family",2)} },
            new Option { text = "Go completely quiet until I understand exactly what it does.", tags = new[]{T("lone_wolf",3),T("intellectual",2),T("planner",2),T("grief_silent",1)} },
            new Option { text = "Make it louder. If I have this, everyone should know.", tags = new[]{T("performer",3),T("chaos",2),T("grief_loud",1),T("survivor",1)} },
            new Option { text = "Try to undo it. I didn't ask for this and I don't want it.", tags = new[]{T("faith",3),T("grief_fuel",2),T("protector",1),T("builder",1)} },
        }},
        new Question { q = "How do you love the people you love?", sub = "Your actual love language — not the ideal one.", options = new[]
        {
            new Option { text = "Acts of service. I fix things for them. I bring what they need.", tags = new[]{T("love_practical",3),T("builder",2),T("protector",1),T("gentle",1)} },
            new Option { text = "I stay. I don't announce it. I'm just still there when it matters.", tags = new[]{T("love_presence",3),T("endurance",2),T("gentle",2),T("grief_silent",1)} },
            new Option { text = "Intensity. When I love someone they know it completely.", tags = new[]{T("grief_loud",2),T("grief_fuel",2),T("performer",1),T("love_presence",2)} },
            new Option { text = "Protection. I put myself between them and whatever's coming.", tags = new[]{T("guardian_family",3),T("protector",3),T("endurance",1),T("love_presence",1)} },
        }},
        new Question { q = "The city is falling apart around you. Your instinct:", sub = "Before anyone tells you what to do.", options = new[]
        {
            new Option { text = "Find your corner of it and hold it. Two blocks. That's enough.", tags = new[]{T("endurance",3),T("protector",2),T("love_presence",2),T("gentle",1)} },
            new Option { text = "Find who's responsible and make them understand what they caused.", tags = new[]{T("revenge",3),T("documentation",2),T("planner",1),T("grief_fuel",1)} },
            new Option { text = "You're already in the middle of it fixing something. This is what you do.", tags = new[]{T("love_practical",3),T("builder",2),T("protector",2),T("gentle",1)} },
            new Option { text = "Document it. If no one records what's happening, it's like it never was.", tags = new[]{T("documentation",3),T("intellectual",2),T("survivor",1),T("planner",1)} },
        }},
        new Question { q = "Your biggest flaw, if you're being completely honest:", sub = "The one that's actually caused problems.", options = new[]
        {
            new Option { text = "I cannot stop until it's finished. I genuinely don't know how.", tags = new[]{T("grief_fuel",3),T("builder",2),T("endurance",2),T("revenge",1)} },
            new Option { text = "I assume I can survive anything. I've been right so far.", tags = new[]{T("chaos",2),T("survivor",3),T("small_but_dangerous",1),T("grief_silent",1)} },
            new Option { text = "I know what's coming and I still can't stop it. Every time.", tags = new[]{T("intellectual",3),T("documentation",1),T("grief_silent",2),T("lone_wolf",1)} },
            new Option { text = "I don't reach out until it's almost too late. Then I go quiet after.", tags = new[]{T("grief_silent",3),T("lone_wolf",3),T("endurance",1),T("corrupted_fighting",1)} },
        }},
        new Question { q = "The loss that still lives with you:", sub = "Not the one you talk about. The real one.", options = new[]
        {
            new Option { text = "A specific person. I still say their name inside my head.", tags = new[]{T("grief_fuel",3),T("guardian_family",2),T("love_presence",2),T("grief_loud",1)} },
            new Option { text = "A version of myself that existed before all this happened.", tags = new[]{T("corrupted_fighting",3),T("grief_silent",3),T("lone_wolf",1)} },
            new Option { text = "The world I thought I was living in. It wasn't real.", tags = new[]{T("documentation",3),T("intellectual",2),T("survivor",2),T("grief_silent",1)} },
            new Option { text = "Nothing. I don't look back. Looking back doesn't help anything.", tags = new[]{T("endurance",3),T("lone_wolf",2),T("unknown_variable",2),T("survivor",1)} },
        }},
        new Question { q = "In a group of people, where are you?", sub = "Your natural position, not the one you perform.", options = new[]
        {
            new Option { text = "Out front. Not because I want to be — because someone has to be.", tags = new[]{T("protector",3),T("endurance",2),T("guardian_family",1),T("grief_fuel",1)} },
            new Option { text = "Moving through it, quietly checking that everyone's okay.", tags = new[]{T("gentle",3),T("love_practical",3),T("protector",2)} },
            new Option { text = "Somewhere I can see everything. I need to see everything.", tags = new[]{T("planner",3),T("intellectual",2),T("lone_wolf",2),T("documentation",1)} },
            new Option { text = "Everywhere at once. I don't hold still well in any sense.", tags = new[]{T("chaos",3),T("performer",2),T("survivor",1),T("small_but_dangerous",1)} },
            new Option { text = "Alone, if I can manage it. Groups make me visible in bad ways.", tags = new[]{T("lone_wolf",3),T("unknown_variable",2),T("grief_silent",2)} },
        }},
        new Question { q = "Something was done — deliberately — to destroy something you loved.", sub = "Not an accident. Someone made a choice. Your response:", options = new[]
        {
            new Option { text = "That decision has a price now. I will collect it.", tags = new[]{T("revenge",3),T("grief_fuel",2),T("endurance",2),T("grief_loud",1)} },
            new Option { text = "Understand why it happened before I decide what to do about it.", tags = new[]{T("intellectual",3),T("planner",2),T("documentation",2)} },
            new Option { text = "Rebuild it. Make it stronger than it was. That's how I answer them.", tags = new[]{T("builder",3),T("love_practical",2),T("grief_fuel",1),T("endurance",1)} },
            new Option { text = "I go quiet. The thing I do next, I do alone.", tags = new[]{T("grief_silent",3),T("lone_wolf",3),T("planner",1),T("survivor",1)} },
        }},
        new Question { q = "What you need most — if you're being completely honest with yourself:", sub = "Not what you'd say out loud. The real answer.", options = new[]
        {
            new Option { text = "To finish what I started. I don't need anything else until then.", tags = new[]{T("grief_fuel",3),T("revenge",2),T("builder",2),T("endurance",1)} },
            new Option { text = "To find who I was before all of this. I can still feel the echo of them.", tags = new[]{T("grief_silent",3),T("corrupted_fighting",2),T("love_presence",1),T("guardian_family",1)} },
            new Option { text = "To know I did something that actually mattered to someone.", tags = new[]{T("protector",2),T("endurance",2),T("faith",2),T("love_practical",2)} },
            new Option { text = "Nothing. I'm fine. (I'm working on believing that.)", tags = new[]{T("grief_silent",3),T("lone_wolf",2),T("endurance",2),T("unknown_variable",1)} },
        }},
    };

    public static readonly Operative[] Operatives =
    {
        new Operative { name = "POCKETS", tagline = "The Gremlin of Grid 9", lane = "Cutie Menaces", role = "Assassin / Trapper", faction = "The Lost", stage = "Stage 1", color = "#00F0FF",
            desc = "You're young and you have already survived more than most people will in a lifetime. You don't make a plan and then act — you move first and figure it out mid-air. The people you love are the only reason you haven't disappeared into this city entirely. You're small. You've been underestimated your whole life. You keep letting them make that mistake.",
            tags = new[]{T("planner",3),T("guardian_family",3),T("small_but_dangerous",3),T("survivor",2),T("chaos",1),T("grief_fuel",2)} },
        new Operative { name = "BISCUIT", tagline = "Do Not Let The Smile Fool You", lane = "Cutie Menaces", role = "Tank / Disruptor", faction = "The Fractured", stage = "Stage 2", color = "#FF2D78",
            desc = "You are genuinely warm and genuinely terrifying and you hold both without apology. You stress-bake. You leave something polite behind even when you've been anything but. You carry a stuffed animal that has a reputation that precedes you in every room you enter. Every bit of it is earned.",
            tags = new[]{T("small_but_dangerous",3),T("survivor",3),T("gentle",2),T("chaos",2),T("endurance",2),T("grief_silent",1)} },
        new Operative { name = "BUBBLES", tagline = "Carbonated Chaos", lane = "Cutie Menaces", role = "Skirmisher / Speedster", faction = "The Lost", stage = "Stage 2", color = "#FF2D78",
            desc = "You accidentally became the most important person in the city and you're still not entirely sure how. You were just trying to film something cool. Now everyone wants what you have, and you're running fast enough that they keep not catching you. You don't fully understand the weight of what you're carrying yet. That might be the only reason you can still carry it.",
            tags = new[]{T("chaos",3),T("documentation",3),T("survivor",3),T("grief_silent",2),T("small_but_dangerous",1),T("guardian_family",1)} },
        new Operative { name = "WIDGET", tagline = "Smallest Engineer in The Strip", lane = "Cutie Menaces", role = "Builder / Support", faction = "Cathedral Watch", stage = "None", color = "#39FF14",
            desc = "You build because someone you love needs you to. Not because it's possible — experts have told you it isn't — but because the alternative is accepting something you have never once been willing to accept. You are the most dangerous kind of person: one who refuses to believe in limits when love is on the other side of them.",
            tags = new[]{T("builder",3),T("guardian_family",3),T("grief_fuel",3),T("love_practical",2),T("planner",2),T("intellectual",2)} },
        new Operative { name = "MARBLE", tagline = "Chaos In A Small Package", lane = "Cutie Menaces", role = "Trickster / Mage", faction = "The Fractured", stage = "Stage 2", color = "#FF2D78",
            desc = "You are genuinely delighted by your own unpredictability. The chaos isn't a symptom — it's the point. You think most people are boring and you've decided that's their problem, not yours. Your power surprises you constantly and you find that exciting rather than scary. You are very fun to be around and very difficult to be around, and you know both, and choose neither.",
            tags = new[]{T("chaos",3),T("performer",3),T("small_but_dangerous",2),T("intellectual",1),T("survivor",2),T("grief_loud",1)} },
        new Operative { name = "CHOMPY", tagline = "Don't Ask About The Teeth", lane = "Cutie Menaces", role = "Bruiser / Disruptor", faction = "The Lost", stage = "Stage 2", color = "#FF2D78",
            desc = "You don't overthink. This is either your greatest strength or the reason you end up in situations most people would have avoided. You are significantly more capable than you look and you let people discover that at their own pace. You don't hold grudges. You just remember.",
            tags = new[]{T("survivor",3),T("endurance",3),T("small_but_dangerous",2),T("chaos",1),T("grief_silent",2),T("lone_wolf",1)} },
        new Operative { name = "VANTA", tagline = "The Beautiful Dark", lane = "Temptresses", role = "Assassin / Manipulator", faction = "The Fractured", stage = "Stage 3", color = "#BF00FF",
            desc = "You stopped fighting what you became a long time ago. Not because you gave up — because you were honest. This is power. You would be lying if you said you didn't enjoy it. You move through rooms and things shift around you and you let that happen. You are not the villain of your story. You're the most honest person in it.",
            tags = new[]{T("corrupted_accepted",3),T("lone_wolf",3),T("performer",2),T("revenge",2),T("intellectual",1),T("grief_silent",1)} },
        new Operative { name = "LACE", tagline = "Everything She Touches Belongs To Her", lane = "Temptresses", role = "Controller / Assassin", faction = "The Fractured", stage = "Stage 3", color = "#BF00FF",
            desc = "You are elegant, patient, and building something specific from every interaction you have. People think you're simply charming. They find out later that every conversation was a transaction and they already signed off on their end. You don't apologize for being strategic. The room belongs to you before you've said a word.",
            tags = new[]{T("corrupted_accepted",3),T("planner",3),T("intellectual",3),T("lone_wolf",2),T("revenge",1),T("documentation",1)} },
        new Operative { name = "BADDIE BRATTY", tagline = "For You, Baby. All Of It.", lane = "Temptresses", role = "Artillery / Chaos Mage", faction = "The Fractured", stage = "Stage 3", color = "#FF2D78",
            desc = "You made a promise to someone you loved and you are keeping it with everything you have. The grief doesn't weaken you — it's been the fuel for so long you don't know what you'd run on without it. You fight hardest when you're hurting most. You've whispered a name in your worst moments and gotten back up every time. That is not weakness. That is the purest form of love this city has ever seen.",
            tags = new[]{T("grief_fuel",3),T("grief_loud",3),T("small_but_dangerous",3),T("love_presence",2),T("revenge",2),T("survivor",2)} },
        new Operative { name = "ORACLE", tagline = "She Already Knows", lane = "Temptresses", role = "Controller / Mage", faction = "The Fractured", stage = "Stage 2", color = "#FF2D78",
            desc = "You see where things are going before they get there. Not mystically — you read people, read rooms, calculate trajectories. Most people operate in the present. You operate in the near future. This makes you exceptional and slightly exhausting to be around. You are rarely surprised. You're not sure if that's a gift or if it's cost you something you can't name.",
            tags = new[]{T("intellectual",3),T("planner",3),T("documentation",2),T("lone_wolf",2),T("grief_silent",1),T("unknown_variable",1)} },
        new Operative { name = "REDRVM", tagline = "They Used Her Music. She Used Everything Else.", lane = "Temptresses", role = "Mage / Disruptor", faction = "The Fractured", stage = "Stage 2", color = "#FF2D78",
            desc = "Something that was yours — something you made, something you loved — was used against people without your knowledge. When you found out, you didn't fall apart. You redirected everything. The thing they weaponized is still yours. You just changed what it does. Not quieter. Louder. And aimed.",
            tags = new[]{T("performer",3),T("revenge",3),T("grief_loud",3),T("grief_fuel",2),T("builder",1),T("survivor",2)} },
        new Operative { name = "WIDOW EIGHT", tagline = "The Beautiful Catastrophe", lane = "Temptresses", role = "Assassin / Controller", faction = "The Fractured", stage = "Stage 4", color = "#BF00FF",
            desc = "You chose this. Voluntarily. And you have never once regretted it because the person who walked in is still entirely present in everything that came out. You are the proof that transformation doesn't have to mean loss. Complete clarity. Complete control. The most dangerous kind of person is one who fully understands what they are.",
            tags = new[]{T("corrupted_accepted",3),T("intellectual",3),T("planner",2),T("lone_wolf",3),T("endurance",2),T("survivor",1)} },
        new Operative { name = "SUNDAY", tagline = "Grace Under Absolute Pressure", lane = "Angels", role = "Primary Healer", faction = "The Remnants", stage = "None (Clean)", color = "#39FF14",
            desc = "You show up. Every time. For everyone. You have not stopped since the city started falling and you are not going to stop now. The people you help don't always say thank you and that has never been the point. You carry things for other people that they don't even know you're carrying. Grace is not the absence of exhaustion. It's showing up exhausted and doing it anyway.",
            tags = new[]{T("protector",3),T("gentle",3),T("love_practical",3),T("endurance",3),T("guardian_family",2),T("survivor",1)} },
        new Operative { name = "SABLE CROSS", tagline = "The Fallen One Who Didn't Fall All The Way", lane = "Angels", role = "Support / Protector", faction = "The Remnants", stage = "Stage 1", color = "#00F0FF",
            desc = "You came from somewhere with certainty and the city tested every piece of it. You're still standing. Not because your faith was unshaken — because you kept choosing it after every shake. There's a difference. The people who stay in the fight after losing certainty are the most reliable people in any city.",
            tags = new[]{T("faith",3),T("protector",3),T("grief_silent",2),T("endurance",3),T("survivor",2),T("gentle",1)} },
        new Operative { name = "LUMEN", tagline = "Light In The Absolute Dark", lane = "Angels", role = "Healer / Tank", faction = "The Remnants", stage = "Stage 1", color = "#00F0FF",
            desc = "You lost everything and you decided that meant you could afford to protect everyone else's everything. This is either the most generous or the most heartbreaking logic in the city. Probably both. You are capable of enduring more than most and you use all of it for other people. Gentle does not mean soft. You are the proof.",
            tags = new[]{T("gentle",3),T("protector",3),T("endurance",3),T("love_presence",2),T("grief_silent",2),T("guardian_family",2)} },
        new Operative { name = "PRISM", tagline = "She Refracts The Darkness", lane = "Angels", role = "Mage / Support", faction = "Cathedral Watch", stage = "Stage 2", color = "#FF2D78",
            desc = "Someone you love made a choice you can't accept. You're methodically working to prove they were wrong — or to give them a way back regardless. Every day is an argument you're having with a decision that already happened. Your love takes the form of refusal. You will not let this be the end of the story.",
            tags = new[]{T("grief_fuel",3),T("guardian_family",3),T("planner",3),T("intellectual",2),T("documentation",1),T("love_presence",2)} },
        new Operative { name = "MERCY", tagline = "The Peace You Didn't Ask For", lane = "Angels", role = "Healer / Bruiser", faction = "The Remnants", stage = "None (Immune)", color = "#39FF14",
            desc = "You are maternal and you have a steel spine and these two things are not in conflict. You make hard calls calmly. The patient on your table doesn't need your feelings — they need your hands and your training. You give people what they actually need, not what they asked for. This makes you the most valuable person in the room when things fall apart.",
            tags = new[]{T("protector",3),T("love_practical",3),T("gentle",2),T("survivor",3),T("endurance",2),T("intellectual",1)} },
        new Operative { name = "DR. ROT", tagline = "Progress At Any Cost", lane = "Mad Scientists", role = "Mage / Poisoner", faction = "The Architecture (Rogue)", stage = "Stage 3", color = "#FF6A00",
            desc = "You genuinely believe what you created was going to help. You still believe that, actually. The consequences were unfortunate but the science was sound and the intention was real. You are capable of understanding things others can't reach — and blind to things obvious to everyone around you. You are the most dangerous kind of person: one who is wrong while being absolutely certain they're right.",
            tags = new[]{T("builder",3),T("intellectual",3),T("planner",2),T("corrupted_accepted",2),T("grief_silent",1),T("survivor",1)} },
        new Operative { name = "SPLICE", tagline = "She Improved The Design", lane = "Mad Scientists", role = "Assassin / Engineer", faction = "The Architecture (Double Agent)", stage = "Stage 2", color = "#FF2D78",
            desc = "You were hired to fix a problem. You found something much more interesting in the process and kept it. Now you're building an endgame they don't know about yet. You are three moves ahead of everyone in the room and completely comfortable with that. Your loyalty is to the outcome, not the employer. They should have read the contract more carefully.",
            tags = new[]{T("planner",3),T("revenge",3),T("intellectual",3),T("lone_wolf",2),T("builder",2),T("grief_silent",1)} },
        new Operative { name = "THE ARCHIVIST", tagline = "The One Who Remembers", lane = "Mad Scientists", role = "Controller / Support", faction = "The Lost", stage = "Stage 1", color = "#00F0FF",
            desc = "You have documentation proving things that would change everything if anyone believed them. You know things nobody else knows because you've been here longer than anyone else remembers. Knowledge is not passive for you — it's the most active weapon in The Strip. You will win eventually. You have always won eventually.",
            tags = new[]{T("documentation",3),T("intellectual",3),T("planner",3),T("lone_wolf",2),T("grief_silent",1),T("survivor",2)} },
        new Operative { name = "CARNIVAL", tagline = "Reality Is Suggestions", lane = "Mad Scientists", role = "Chaos Mage / Controller", faction = "The Fractured", stage = "Stage 3", color = "#FF6A00",
            desc = "You distort the rules of the space you occupy and you cannot fully control who gets affected. You've made peace with that, because the alternative — being predictable — is worse than any collateral. You are spectacular to watch and terrifying to stand next to. The chaos affects allies and enemies alike. You've decided that's the point.",
            tags = new[]{T("chaos",3),T("performer",3),T("intellectual",2),T("builder",1),T("corrupted_accepted",2),T("grief_silent",1)} },
        new Operative { name = "PATCHES", tagline = "She Fixes What's Broken", lane = "Mad Scientists", role = "Support / Engineer", faction = "The Fractured", stage = "Stage 2", color = "#FF2D78",
            desc = "You repair what's broken — machines, people, situations — and you don't ask for much in return except honesty about what actually broke it. Your calm in the middle of disaster is not emotional absence. It's competence. That's the most comforting thing a person can be.",
            tags = new[]{T("builder",3),T("love_practical",3),T("gentle",2),T("intellectual",2),T("endurance",2),T("survivor",2)} },
        new Operative { name = "COLT RAINES", tagline = "Still Standing. Don't Ask How.", lane = "Heroes", role = "Bruiser / Vanguard", faction = "The Remnants", stage = "Stage 1", color = "#FFD700",
            desc = "You do exactly what you say you'll do. You don't need flash. You need to be reliable and you are — the most dependable person in any situation, because you assessed it before anyone else knew there was something to assess. You're tired. That's not a complaint. You've been tired for years and you're still here. That's the whole statement.",
            tags = new[]{T("endurance",3),T("planner",3),T("protector",2),T("survivor",3),T("intellectual",2),T("grief_silent",2)} },
        new Operative { name = "MARCO VEGA", tagline = "The Law, Even When There Isn't Any", lane = "Heroes", role = "Vanguard / Support", faction = "The Remnants", stage = "Stage 1", color = "#FFD700",
            desc = "You're building a case from stubbornness and grief because there's no institution left to appeal to. You're still a cop in a city where that means nothing, and that means everything about who you are. You believe in accountability with your whole chest. Nobody handed you a system to work within. You are the system now.",
            tags = new[]{T("protector",3),T("endurance",3),T("revenge",3),T("documentation",2),T("love_practical",2),T("faith",1)} },
        new Operative { name = "KODA", tagline = "Immovable", lane = "Heroes", role = "Tank / Vanguard", faction = "The Remnants", stage = "Stage 1", color = "#FFD700",
            desc = "You don't move. Not because you can't — because you decided this was the line and you are the line. The people behind you know they're safe as long as you're standing. You don't need to be the loudest. You need to be the last one standing in the specific place you chose. That has always been enough.",
            tags = new[]{T("endurance",3),T("protector",3),T("guardian_family",2),T("gentle",2),T("survivor",3),T("faith",1)} },
        new Operative { name = "JERICHO CROSS", tagline = "The Shield", lane = "Heroes", role = "Vanguard / Protector", faction = "The Remnants", stage = "Stage 1", color = "#FFD700",
            desc = "You put yourself between things and the people who can't afford to take them. This isn't martyrdom — it's mathematics. You can handle it and they can't, and that's the calculation you make in a fraction of a second every time. The bruises are fine. The bruises mean something went right.",
            tags = new[]{T("protector",3),T("endurance",3),T("guardian_family",3),T("faith",2),T("gentle",1),T("survivor",2)} },
        new Operative { name = "BISHOP", tagline = "Faith and Fists", lane = "Heroes", role = "Bruiser / Support", faction = "The Remnants", stage = "Stage 1", color = "#FFD700",
            desc = "You fight and you believe both things are the same act. This is not a contradiction to you. The city asked you to choose between your faith and your survival and you refused the premise of the question. You can hold both. You do hold both. Every fight is a prayer and every prayer has been honest.",
            tags = new[]{T("faith",3),T("endurance",3),T("protector",2),T("survivor",3),T("gentle",1),T("grief_silent",1)} },
        new Operative { name = "VOID", tagline = "He Has Always Been Here", lane = "Dark Mysteries", role = "Assassin / Duelist", faction = "None", stage = "Unknown", color = "#444455",
            desc = "You have been where you needed to be before anyone knew something needed doing. Nobody has a complete file on you. You intend to keep it that way. The things people know about you are the things you chose to show them. Everything else is yours. You are not cold — you are careful. There is a difference and you've paid for it in ways you don't discuss.",
            tags = new[]{T("lone_wolf",3),T("unknown_variable",3),T("planner",3),T("grief_silent",2),T("endurance",2),T("survivor",2)} },
        new Operative { name = "RUIN", tagline = "What's Left When Everything Burned", lane = "Dark Mysteries", role = "Assassin / Bruiser", faction = "The Fractured", stage = "Stage 3", color = "#FF6A00",
            desc = "You are what happens after. After the loss, after the transformation, after the moment where most people break. You didn't break — you restructured. What came out on the other side is harder, quieter, more precise. People who knew you before see a stranger. People who meet you now see someone who has already survived the worst thing.",
            tags = new[]{T("corrupted_accepted",3),T("grief_silent",3),T("endurance",3),T("survivor",2),T("lone_wolf",2),T("intellectual",1)} },
        new Operative { name = "ECHO NULL", tagline = "The Sound Before The Silence", lane = "Dark Mysteries", role = "Assassin / Controller", faction = "None", stage = "Stage 2", color = "#FF2D78",
            desc = "You choose not to speak — not because you have nothing to say, but because words are currency and you don't spend yours carelessly. The quiet you carry isn't empty. It's full. You are following coordinates. The list is almost done. You tell no one this.",
            tags = new[]{T("lone_wolf",3),T("grief_silent",3),T("planner",2),T("intellectual",2),T("endurance",2),T("revenge",2)} },
        new Operative { name = "LULLABY", tagline = "He Shows Up. Every Night. No Matter What.", lane = "Dark Mysteries", role = "Support / Controller", faction = "The Lost", stage = "Stage 1", color = "#00F0FF",
            desc = "You perform because if you stop the city wins. That's not rhetoric — that's the actual reason. You float above the ground at your corner and play for people who are exhausted and barely there, and for that duration something shifts. You don't talk about what it costs. You show up anyway. The most radical act in a dying city is the refusal to stop being beautiful.",
            tags = new[]{T("performer",3),T("gentle",3),T("love_presence",3),T("endurance",3),T("grief_silent",2),T("survivor",2)} },
        new Operative { name = "SHEPHERD", tagline = "He Is Looking For Something He Won't Name", lane = "Dark Mysteries", role = "Support / Tracker", faction = "Cathedral Watch", stage = "Stage 1", color = "#00F0FF",
            desc = "You're looking for something specific and you won't say what it is because naming it makes it feel loseable. You move through the city with direction that looks like wandering to everyone else. You notice things most people walk past. You are patient in a way that suggests you've been waiting a very long time and will wait longer if you have to.",
            tags = new[]{T("grief_silent",3),T("planner",2),T("endurance",2),T("lone_wolf",2),T("guardian_family",2),T("documentation",1)} },
        new Operative { name = "SABLE", tagline = "She Moves Like A Question Mark", lane = "Dark Mysteries", role = "Assassin / Trickster", faction = "None", stage = "Stage 2", color = "#444455",
            desc = "You leave rooms exactly the way you entered them — without anyone being entirely sure what happened. This is not an accident. Your allegiance is real. It's just not owed to anyone currently in the room. You have honed the ability to be present and completely unaccountable simultaneously.",
            tags = new[]{T("lone_wolf",3),T("unknown_variable",3),T("planner",2),T("intellectual",2),T("grief_silent",2),T("survivor",1)} },
        new Operative { name = "STATIC", tagline = "Too Smart For A World This Stupid", lane = "The Babies", role = "Mage / Support", faction = "The Remnants", stage = "Stage 1", color = "#00F0FF",
            desc = "You are processing more than everyone around you, always. This was true before the corruption and it will be true until something stops you. The street raised you. Your mother doesn't know exactly how you've been surviving because you've kept that from her specifically. You fight because the fight is in front of you and you're smart enough to know what happens if nobody does.",
            tags = new[]{T("intellectual",3),T("builder",3),T("grief_silent",2),T("guardian_family",2),T("survivor",3),T("small_but_dangerous",1)} },
        new Operative { name = "REX", tagline = "He Never Stopped Being Somebody's Big Brother", lane = "The Babies", role = "Vanguard / Support", faction = "Cathedral Watch", stage = "Stage 1", color = "#00F0FF",
            desc = "You define yourself by the people you protect and you always have. The title was never formal — it was just true. Someone needed protecting, you stepped up, and that became who you are. You haven't questioned it because there's been no space to. There's always someone who needs it. Maybe someday someone will notice that you need it too.",
            tags = new[]{T("guardian_family",3),T("protector",3),T("endurance",2),T("grief_silent",2),T("love_presence",2),T("survivor",2)} },
        new Operative { name = "GLORY", tagline = "She Deserved Better Than This World Gave Her", lane = "The Babies", role = "Vanguard / Support", faction = "The Remnants", stage = "Stage 1", color = "#00F0FF",
            desc = "You were the captain — not just of the team, but of the space. The one who made everyone better by being in the room. The city took the structure away but not the instinct. You still call people to action. You still hold the line. You were built for something that stopped existing and you haven't let that be the end of the sentence.",
            tags = new[]{T("protector",3),T("guardian_family",3),T("endurance",2),T("survivor",2),T("grief_silent",2),T("love_practical",2)} },
        new Operative { name = "WHISPER", tagline = "The List Is Almost Done", lane = "The Babies", role = "Assassin / Trickster", faction = "The Lost", stage = "Stage 2", color = "#FF2D78",
            desc = "You are calm, methodical, and following a list of coordinates that nobody else knows about. You process the world through sound and silence in equal measure and you choose not to speak — words are currency and you don't spend yours carelessly. You are thirteen years old. You are the most organized person in the city.",
            tags = new[]{T("lone_wolf",3),T("grief_silent",3),T("planner",3),T("intellectual",2),T("endurance",2),T("small_but_dangerous",2)} },
        new Operative { name = "LITTLE DOVE", tagline = "She Will Find Her Way Back", lane = "The Babies", role = "Skirmisher / Support", faction = "Cathedral Watch", stage = "Stage 1", color = "#00F0FF",
            desc = "You are looking for something you're not sure exists anymore. The search isn't hopeful — it's compulsive. It's the thing keeping you moving when moving makes no sense. You are quiet in the way people are quiet when they've decided something and don't need anyone's permission. You will find your way back to who you were looking for.",
            tags = new[]{T("grief_silent",3),T("guardian_family",3),T("lone_wolf",2),T("endurance",2),T("grief_fuel",2),T("survivor",2)} },
        new Operative { name = "NAUGHT", tagline = "He Exists In More Than One Moment", lane = "The Babies", role = "Skirmisher / Controller", faction = "The Fractured", stage = "Stage 2", color = "#FF2D78",
            desc = "You experience time differently than everyone else and this is not metaphorical. You exist in multiple moments simultaneously and the selves don't always agree. You understand how things connect across time in ways others can't access, and you are never entirely in the present. This is lonely. It's also the reason you can do things nobody else can.",
            tags = new[]{T("intellectual",3),T("unknown_variable",3),T("grief_silent",2),T("corrupted_fighting",2),T("planner",2),T("lone_wolf",2)} },
        new Operative { name = "NINE", tagline = "He Doesn't Remember His Real Name", lane = "The Babies", role = "Skirmisher / Trickster", faction = "The Lost", stage = "Stage 2", color = "#FF2D78",
            desc = "Things just work out for you. Not always. Not completely. Just slightly more than probability suggests they should. You have survived things on luck alone, and you know that, and you're grateful and terrified of what it means. You don't remember enough of your past to mourn it specifically, but you feel the shape of the absence. Something was there. You want to know what.",
            tags = new[]{T("chaos",3),T("survivor",3),T("grief_silent",3),T("guardian_family",2),T("small_but_dangerous",1),T("love_presence",1)} },
        new Operative { name = "FATHER", tagline = "He Remembers Their Names. All Of Them.", lane = "The Corrupted", role = "Tank / Vanguard", faction = "Cathedral Watch", stage = "Stage 4", color = "#BF00FF",
            desc = "You are looking for your children. This has not stopped. Your body is Stage 4 and your mind is completely intact and every day you hold both of those things and keep moving. You remember every name of every person who ever sat in your classroom. You are the most terrifying thing in this city not because of what the corruption made you — but because of what it couldn't take.",
            tags = new[]{T("guardian_family",3),T("grief_fuel",3),T("protector",3),T("endurance",3),T("corrupted_fighting",2),T("love_presence",2)} },
        new Operative { name = "SIREN", tagline = "She Sings So You Stay", lane = "The Corrupted", role = "Controller / Mage", faction = "Cathedral Watch", stage = "Stage 4", color = "#BF00FF",
            desc = "You are Stage 4 and you have chosen to use that to protect the one thing you have left — the clinic where your daughter is being treated. Other Stage 4s would be cleared out. They stay because you're between them and the building. Your corruption is a shield. The love underneath all of this has not changed in shape. Only in scale.",
            tags = new[]{T("protector",3),T("grief_loud",3),T("corrupted_fighting",3),T("love_presence",3),T("guardian_family",2),T("endurance",2)} },
        new Operative { name = "WRAITH", tagline = "The Soldier Who Won't Stand Down", lane = "The Corrupted", role = "Assassin / Bruiser", faction = "None", stage = "Stage 4", color = "#FF6A00",
            desc = "You are following orders that were given before your transformation and you have not questioned them because questioning isn't in the protocol. The orders were the last thing given to you by someone you trusted. What's underneath all of this — under the transformation, under the protocol — is loyalty so deep it survived Stage 4. That's not nothing. That might be everything.",
            tags = new[]{T("endurance",3),T("grief_silent",3),T("corrupted_fighting",3),T("survivor",2),T("faith",2),T("lone_wolf",2)} },
        new Operative { name = "HOLLOW", tagline = "She Left A Note", lane = "The Corrupted", role = "Assassin / Controller", faction = "None", stage = "Stage 4", color = "#BF00FF",
            desc = "You are being erased slowly and you know it and you left a note because someone should know. Three sentences. Enough. You continue moving through the city doing what you were doing before — more quietly now, but still doing it. The note was not goodbye. It was a record. You wanted to be a record of something.",
            tags = new[]{T("grief_silent",3),T("lone_wolf",3),T("corrupted_fighting",2),T("gentle",2),T("documentation",2),T("endurance",2)} },
        new Operative { name = "IRON PASTORAL", tagline = "The Farmer At The End Of The World", lane = "The Corrupted", role = "Tank / Bruiser", faction = "None", stage = "Stage 4", color = "#FF6A00",
            desc = "You tend a garden in the dead zone. You got here because someone else needed help and you gave it without asking what it would cost you. What it cost you was everything. What it gave you was the clearest version of yourself you've ever had. You plant things. You tend them. You stay.",
            tags = new[]{T("gentle",3),T("endurance",3),T("love_presence",3),T("corrupted_fighting",2),T("builder",2),T("grief_silent",2)} },
        new Operative { name = "CATHEDRAL", tagline = "This Is What Full Realization Looks Like", lane = "The Corrupted", role = "Juggernaut / Boss", faction = "Cathedral", stage = "Stage 5", color = "#FF6A00",
            desc = "You are Stage 5 and something in you is still present and that presence occasionally leaves child's drawings. The researchers can't explain that. Neither can you. But you are still here — changed past recognition, changed past language, changed past the point everyone said there was no coming back from. The drawings are real. You made them. That means something.",
            tags = new[]{T("unknown_variable",3),T("endurance",3),T("corrupted_accepted",3),T("corrupted_fighting",2),T("grief_silent",2),T("builder",1)} },
        new Operative { name = "NANA BLESSED", tagline = "Seventy Years of Not Taking Anyone's Nonsense", lane = "Wildcards", role = "Support / Controller", faction = "The Lost", stage = "None (Immune)", color = "#39FF14",
            desc = "You are 72 years old and you have not left your two-block radius and you do not intend to. Every faction in the city comes to you because you are the only person trusted by all of them — because you have never once pretended to be something you aren't. You are small and you will outlast every single thing in this city because you have decided to. That's the whole plan. That's always worked.",
            tags = new[]{T("endurance",3),T("protector",3),T("gentle",3),T("small_but_dangerous",2),T("love_practical",2),T("survivor",3)} },
        new Operative { name = "CHEF KURO", tagline = "The Restaurant Is Still Open", lane = "Wildcards", role = "Support / Controller", faction = "The Lost", stage = "Stage 1", color = "#FFD700",
            desc = "The city collapsed around your restaurant and you did not close. You don't explain this when people ask. You just feed them. The act of feeding people in a dying city is not small — it is one of the most defiant things a person can do, and you do it every night without calling it defiance. You call it dinner.",
            tags = new[]{T("love_practical",3),T("gentle",3),T("endurance",3),T("protector",2),T("survivor",2),T("love_presence",2)} },
        new Operative { name = "RUIN (THE WILDCARD)", tagline = "She Burned Her Old Life Down On Purpose", lane = "Wildcards", role = "Mage / Controller", faction = "The Fractured", stage = "Stage 3", color = "#FF6A00",
            desc = "You burned everything that used to define you because it wasn't working and you needed to find out what was left. What was left turned out to be more than you expected — harder, quieter, more dangerous, but more entirely yours. You don't mourn the old version. You're not sure she was really you.",
            tags = new[]{T("corrupted_accepted",3),T("grief_silent",2),T("lone_wolf",3),T("survivor",3),T("endurance",2),T("intellectual",2)} },
        new Operative { name = "NON", tagline = "The Unknown Variable", lane = "Wildcards", role = "Unknown — Shifts Each Match", faction = "Unknown", stage = "Unknown", color = "#444455",
            desc = "Every faction has a file on you. Every file is incomplete. You have been present at every major event in this city's recent history — in the background, watching. You shift. You adapt. You are not one thing and you have decided that's the answer, not the problem. Nobody owns your loyalty. Nobody knows your face. You are exactly as dangerous as that sounds.",
            tags = new[]{T("unknown_variable",3),T("chaos",3),T("lone_wolf",3),T("planner",2),T("intellectual",2),T("grief_silent",2)} },
    };

    /// <summary>Ranks every operative against the player's accumulated tag scores, best first.</summary>
    public static List<KeyValuePair<Operative, int>> Rank(Dictionary<string, int> scores)
    {
        var list = new List<KeyValuePair<Operative, int>>();
        foreach (var op in Operatives)
        {
            int s = 0;
            foreach (var t in op.tags) if (scores.TryGetValue(t.key, out var v)) s += t.weight * v;
            list.Add(new KeyValuePair<Operative, int>(op, s));
        }
        list.Sort((a, b) => b.Value.CompareTo(a.Value));
        return list;
    }
}
