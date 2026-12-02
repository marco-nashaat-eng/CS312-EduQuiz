using System;
using System.Collections.Generic;
using System.Drawing;

namespace QuizSystem
{
    public class UserAccount
    {
        public string Username { get; set; }
        public string Password { get; set; }
        public string Role { get; set; }
        public string FullName { get; set; }
        public string Email { get; set; }
        public DateTime CreatedAt { get; set; }

        // NULL in the database until the user signs in for the first time
        public DateTime? LastLoginAt { get; set; }

        // Profile pictures are not stored in the database. They are kept in memory for the
        // whole session, so a picture survives logging out and in again (the account object
        // is now rebuilt from the database on every login, so it cannot hold the picture).
        private static readonly Dictionary<string, Image> photos = new Dictionary<string, Image>();

        public Image Photo
        {
            get
            {
                Image found;

                if (photos.TryGetValue(Username.ToLower(), out found))
                    return found;

                return null;
            }
            set
            {
                if (value == null)
                    photos.Remove(Username.ToLower());
                else
                    photos[Username.ToLower()] = value;
            }
        }

        public UserAccount(string username, string password, string role, string fullName)
        {
            Username = username;
            Password = password;
            Role = role;
            FullName = fullName;
            Email = username.ToLower() + "@eduquiz.com";
            CreatedAt = DateTime.Now;
        }
    }
}
