using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace BusTicket.Data.Entities.ScriptSchema;

[Index("UserId", "CreatedAt", Name = "IX_PasswordResetTokens_User")]
public partial class PasswordResetToken
{
    [Key]
    [Column("token_id")]
    public long TokenId { get; set; }

    [Column("user_id")]
    public Guid UserId { get; set; }

    [Column("code_hash")]
    [StringLength(128)]
    [Unicode(false)]
    public string CodeHash { get; set; } = null!;

    [Column("expires_at")]
    [Precision(0)]
    public DateTime ExpiresAt { get; set; }

    [Column("used_at")]
    [Precision(0)]
    public DateTime? UsedAt { get; set; }

    [Column("attempts")]
    public int Attempts { get; set; }

    [Column("created_at")]
    [Precision(0)]
    public DateTime CreatedAt { get; set; }

    [ForeignKey("UserId")]
    [InverseProperty("PasswordResetTokens")]
    public virtual User User { get; set; } = null!;
}
