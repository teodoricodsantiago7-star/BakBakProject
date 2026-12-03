namespace BakBakProject
{
    internal enum UserRole { None, Admin, Staff }

    internal enum OrderType { DineIn, TakeOut }

    /// <summary>
    /// Who is logged in right now. Shared by every form.
    /// </summary>
    internal static class Session
    {
        public static int UserId { get; private set; }
        public static UserRole Role { get; private set; } = UserRole.None;
        public static string Username { get; private set; } = "";
        public static string DisplayName { get; private set; } = "";
        public static OrderType CurrentOrderType { get; set; } = OrderType.DineIn;

        public static void SignIn(int userId, UserRole role, string username, string displayName)
        {
            UserId = userId;
            Role = role;
            Username = username;
            DisplayName = displayName;
            CurrentOrderType = StoreInfo.StartTakeOut ? OrderType.TakeOut : OrderType.DineIn;
            Cart.Clear();
            HeldOrders.Clear();
        }

        public static void Clear()
        {
            UserId = 0;
            Role = UserRole.None;
            Username = "";
            DisplayName = "";
            CurrentOrderType = OrderType.DineIn;
            Cart.Clear();
            HeldOrders.Clear();
        }
    }
}
