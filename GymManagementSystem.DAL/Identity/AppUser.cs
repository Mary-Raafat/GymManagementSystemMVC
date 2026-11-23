using GymManagementSystem.DAL.Models;
using Microsoft.AspNetCore.Identity;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GymManagementSystem.DAL.Identity
{
    public class AppUser:IdentityUser<int>
    {
        public bool IsActive { get; set; }
        public User UserProfile { get; set; } = null!;
    }
}
