namespace PteFloatingSentence.Core.Pte;

internal static class SeedPassages
{
    internal static readonly Passage[] All =
    [
        new("peer-tutoring", 1, "Education", "B1", "Peer tutoring",
        [
            new("s1", "Peer tutoring helps both students learn when each has a chance to explain a concept in their own words.", Role.Main),
            new("s2", "A listener can ask simple questions that help the speaker identify gaps in an explanation.", Role.Support),
            new("s3", "In a maths class, for example, two students might take turns explaining why they chose a particular method to solve a problem.", Role.Example),
            new("s4", "One student may get the right answer but find it difficult to explain the first step.", Role.Example),
            new("s5", "A partner can point to that step and ask for a clearer reason.", Role.Example),
            new("s6", "Teachers still need to give feedback because a pair may agree on the same incorrect idea.", Role.Support),
            new("s7", "A short written question at the end of the activity lets the teacher see what each person now understands without help.", Role.Example),
        ],
        [
            new("i1", "s1", "Peer tutoring helps both students learn when each has a chance to explain a concept in their own words.", ["explain a concept"]),
            new("i2", "s2", "A listener can ask simple questions that help the speaker identify gaps in an explanation.", ["identify gaps"]),
            new("i3", "s6", "Teachers still need to give feedback because a pair may agree on the same incorrect idea.", ["give feedback"]),
        ], ["explain a concept", "identify gaps", "give feedback"],
        "Peer tutoring can help both partners learn by revealing gaps in their explanations, although teachers need to correct shared mistakes."),
        new("spaced-practice", 1, "Education", "B1", "Spaced practice",
        [
            new("s1", "Spaced practice gives learners several chances to remember information over a longer period of time.", Role.Main),
            new("s2", "Trying to recall a word after a break can show whether a learner can still use it without looking at a list.", Role.Support),
            new("s3", "A student studying English might read a new word on Monday and write a short sentence with it on Wednesday.", Role.Example),
            new("s4", "On Friday the student could try to use the same word in a conversation about a different subject.", Role.Example),
            new("s5", "If the word comes to mind easily, the next practice session can wait a few days.", Role.Example),
            new("s6", "A flexible review schedule allows students to spend more time on difficult words while keeping familiar ones in use.", Role.Support),
            new("s7", "Even a short bus ride can provide enough time to review a few items from an earlier lesson.", Role.Example),
        ],
        [
            new("i1", "s1", "Spaced practice gives learners several chances to remember information over a longer period of time.", ["spaced practice"]),
            new("i2", "s2", "Trying to recall a word after a break can show whether a learner can still use it without looking at a list.", ["recall a word"]),
            new("i3", "s6", "A flexible review schedule allows students to spend more time on difficult words while keeping familiar ones in use.", ["review schedule"]),
        ], ["spaced practice", "recall a word", "review schedule"],
        "Spaced practice tests memory after a delay and lets students review difficult words more often while continuing to use familiar ones."),
        new("urban-trees", 1, "Environment", "B1", "Urban trees",
        [
            new("s1", "Urban trees can reduce summer heat in places where people walk or wait for public transport.", Role.Main),
            new("s2", "Their branches provide shade and limit the amount of sunlight that reaches roads and pavements.", Role.Support),
            new("s3", "For example, a bus stop under a large tree can feel much cooler than a nearby stop in direct sunlight.", Role.Example),
            new("s4", "A street with several schools may have many children walking home during the hottest part of the day.", Role.Example),
            new("s5", "Local planners can use maps of these routes to decide where new trees would be most useful.", Role.Example),
            new("s6", "However, young trees need regular watering during dry periods before their roots can reach deeper water.", Role.Support),
            new("s7", "A town that plants hundreds of trees in spring must also make sure it has enough workers and water to care for them throughout the summer.", Role.Example),
        ],
        [
            new("i1", "s1", "Urban trees can reduce summer heat in places where people walk or wait for public transport.", ["summer heat"]),
            new("i2", "s2", "Their branches provide shade and limit the amount of sunlight that reaches roads and pavements.", ["provide shade"]),
            new("i3", "s6", "However, young trees need regular watering during dry periods before their roots can reach deeper water.", ["regular watering"]),
        ], ["summer heat", "provide shade", "regular watering"],
        "Urban trees can reduce summer heat by shading busy streets, although young trees require regular watering in dry weather."),
        new("food-waste", 1, "Environment", "B1", "Food waste",
        [
            new("s1", "Families can reduce food waste by planning meals around the food they already have at home.", Role.Main),
            new("s2", "Taking a few minutes to check supplies before shopping helps people avoid buying more than they need.", Role.Support),
            new("s3", "A shopper might find two carrots and half a bag of potatoes at the back of the fridge.", Role.Example),
            new("s4", "These vegetables could become part of a soup with just a few extra ingredients from the market.", Role.Example),
            new("s5", "Writing a short list makes it easier to remember what is missing when the shop is busy.", Role.Example),
            new("s6", "Another useful habit is to use leftovers in a different meal while they are still fresh.", Role.Support),
            new("s7", "For instance, a small amount of cooked chicken from dinner could go into a sandwich for lunch the next day instead of being thrown away.", Role.Example),
        ],
        [
            new("i1", "s1", "Families can reduce food waste by planning meals around the food they already have at home.", ["food waste"]),
            new("i2", "s2", "Taking a few minutes to check supplies before shopping helps people avoid buying more than they need.", ["check supplies"]),
            new("i3", "s6", "Another useful habit is to use leftovers in a different meal while they are still fresh.", ["use leftovers"]),
        ], ["food waste", "check supplies", "use leftovers"],
        "Families can reduce food waste by checking supplies before shopping and using fresh leftovers in later meals."),
        new("remote-work", 1, "Technology", "B2", "Remote work",
        [
            new("s1", "Remote work changes how employees share knowledge with colleagues who may never visit the same office.", Role.Main),
            new("s2", "Shared records of decisions help people in different time zones understand why a team chose a particular approach.", Role.Support),
            new("s3", "For instance, a designer starting work in Singapore can read the reasons behind a change made by colleagues in London the previous afternoon.", Role.Example),
            new("s4", "A brief account of the alternatives considered can also prevent the designer from repeating an experiment that has already failed.", Role.Example),
            new("s5", "Written records are particularly useful when a project lasts several months and the original team members move on.", Role.Example),
            new("s6", "However, informal learning can suffer when new employees have few opportunities to observe experienced colleagues at work.", Role.Support),
            new("s7", "Some teams therefore arrange short online sessions in which a colleague demonstrates an ordinary task and answers questions as they arise.", Role.Example),
        ],
        [
            new("i1", "s1", "Remote work changes how employees share knowledge with colleagues who may never visit the same office.", ["remote work"]),
            new("i2", "s2", "Shared records of decisions help people in different time zones understand why a team chose a particular approach.", ["shared records"]),
            new("i3", "s6", "However, informal learning can suffer when new employees have few opportunities to observe experienced colleagues at work.", ["informal learning"]),
        ], ["remote work", "shared records", "informal learning"],
        "Remote teams benefit from shared records of decisions across time zones, but new employees may need opportunities to observe colleagues to support informal learning."),
        new("automated-translation", 1, "Technology", "B2", "Automated translation",
        [
            new("s1", "Automated translation can give readers quick access to information published in languages they do not speak.", Role.Main),
            new("s2", "Readers can compare versions of a news story from several countries before choosing which sources deserve closer attention.", Role.Support),
            new("s3", "A student researching urban transport might use a translation tool to scan reports about new railway stations in three cities.", Role.Example),
            new("s4", "The student could then select a small number of articles for more detailed study with a bilingual classmate.", Role.Example),
            new("s5", "This approach saves time when a search produces hundreds of documents with similar titles.", Role.Example),
            new("s6", "However, expressions whose meaning depends on local customs or the immediate context often require human review.", Role.Support),
            new("s7", "A phrase that sounds polite in one language may seem distant or even rude when translated directly into another language, despite the individual words being accurate.", Role.Example),
        ],
        [
            new("i1", "s1", "Automated translation can give readers quick access to information published in languages they do not speak.", ["automated translation"]),
            new("i2", "s2", "Readers can compare versions of a news story from several countries before choosing which sources deserve closer attention.", ["compare versions"]),
            new("i3", "s6", "However, expressions whose meaning depends on local customs or the immediate context often require human review.", ["human review"]),
        ], ["automated translation", "compare versions", "human review"],
        "Automated translation helps readers compare foreign sources quickly, although expressions shaped by local customs or context may require human review."),
    ];
}
