namespace PteFloatingSentence.Core;

public sealed record ConversationTopic(string Title, string Vietnamese, string? Scenario)
{
    public bool IsCustom => Scenario is null;
    public string Resolve(string customText) => Scenario ?? customText.Trim();

    public static IReadOnlyList<ConversationTopic> All { get; } =
    [
        new("Introducing yourself", "Giới thiệu bản thân", "You are a new classmate. Introduce yourself by first name and get to know the learner."),
        new("Custom topic", "Tự nhập chủ đề", null),
        new("Daily routine", "Thói quen hằng ngày", "Compare your daily routines as friends, starting with what you do in the morning."),
        new("Family and friends", "Gia đình và bạn bè", "Chat about a person you enjoy spending time with and what you do together."),
        new("Hobbies", "Sở thích", "Talk about free time and find a hobby you both like."),
        new("My hometown", "Quê hương", "You are visiting the learner's hometown. Ask about a favorite place and local food."),
        new("Favorite food", "Món ăn yêu thích", "You are choosing dinner with a friend. Discuss favorite foods and choose a meal together."),
        new("Weekend plans", "Kế hoạch cuối tuần", "You are a colleague making weekend plans with the learner. Agree on an activity and a time."),
        new("Yesterday", "Kể về ngày hôm qua", "Share one thing you did yesterday and ask the learner about their day. Practice simple past tense naturally."),
        new("Weather", "Thời tiết", "Chat about today's weather and decide whether to go outside or stay in."),
        new("At a café", "Gọi đồ uống", "You are a barista. Take the learner's drink order, ask about size and confirm the price."),
        new("At a restaurant", "Gọi món ở nhà hàng", "You are a waiter. Help the learner order a meal and ask for the bill."),
        new("Shopping", "Mua sắm", "You are a shop assistant. Help the learner choose a shirt by size, color and price."),
        new("Asking for directions", "Hỏi đường", "You are a local near a train station. Help the learner ask for and follow simple directions."),
        new("Taking a taxi", "Đi taxi", "You are a taxi driver. Ask for the destination and discuss the route and fare."),
        new("Hotel check-in", "Nhận phòng khách sạn", "You are a hotel receptionist. Help the learner check in using a fictional booking."),
        new("At the airport", "Ở sân bay", "You work at an airline desk. Help the learner check a bag and find the gate."),
        new("Making an appointment", "Đặt lịch hẹn", "You are a receptionist. Arrange a suitable day and time for an appointment by phone."),
        new("At work", "Giao tiếp ở công ty", "You are a friendly coworker. Discuss today's tasks and offer help with one task."),
        new("Learning English", "Cách học tiếng Anh", "You are a study partner. Ask what the learner finds hard, give one practical English practice tip and try it together."),
        new("A short story", "Nghe và kể chuyện ngắn", "Tell a short, simple story about an everyday event. Then ask the learner about the story, one question at a time.")
    ];
}
