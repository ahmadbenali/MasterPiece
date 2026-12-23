namespace NorthBank.Web.Models;

// in its own table, so reading a user (every login) does not load the picture too
public class UserPhoto
{
    public int UserId { get; set; }
    public byte[] Png { get; set; } = [];
}
