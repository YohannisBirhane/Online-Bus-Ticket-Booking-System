using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace BusTicket.Data.Entities.ScriptSchema;

[Index("RoleName", Name = "UQ_Roles_Name", IsUnique = true)]
public partial class Role
{
    [Key]
    [Column("role_id")]
    public short RoleId { get; set; }

    [Column("role_name")]
    [StringLength(30)]
    [Unicode(false)]
    public string RoleName { get; set; } = null!;

    [Column("description")]
    [StringLength(250)]
    public string? Description { get; set; }

    [Column("permissions")]
    [StringLength(500)]
    public string? Permissions { get; set; }

    [InverseProperty("Role")]
    public virtual ICollection<User> Users { get; set; } = new List<User>();
}
