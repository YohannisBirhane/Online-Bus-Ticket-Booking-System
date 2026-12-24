using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace BusTicket.Data.Entities.ScriptSchema;

[Index("LevelName", Name = "UQ_BusLevels_Name", IsUnique = true)]
public partial class BusLevel
{
    [Key]
    [Column("bus_level_id")]
    public short BusLevelId { get; set; }

    [Column("level_name")]
    [StringLength(30)]
    [Unicode(false)]
    public string LevelName { get; set; } = null!;

    [Column("description")]
    [StringLength(500)]
    public string? Description { get; set; }

    [InverseProperty("BusLevel")]
    public virtual ICollection<Bus> Buses { get; set; } = new List<Bus>();
}
