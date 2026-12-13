using Csomagkuldo.Enums;
using System.ComponentModel.DataAnnotations.Schema;

namespace Csomagkuldo.Models
{
    public class PackageStatusHistory
    {
        public int Id { get; set; }

        public int PackageId { get; set; }

        public int? CourierId { get; set; }

        public int? ChangedByUserId { get; set; }

        public PackageStatus Status { get; set; }

        public string? Description { get; set; }

        public DateTime ChangedAt { get; set; }
            = DateTime.UtcNow;

        [ForeignKey("PackageId")]
        [InverseProperty("StatusHistory")]
        public Package Package { get; set; } = null!;

        [ForeignKey("CourierId")]
        [InverseProperty("PackageStatusChanges")]
        public User? Courier { get; set; }

        [ForeignKey("ChangedByUserId")]
        [InverseProperty("PerformedStatusChanges")]
        public User? ChangedByUser { get; set; }
    }
}
