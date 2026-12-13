using Csomagkuldo.Enums;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Csomagkuldo.Models
{
    public class CourierTask
    {
        public int Id { get; set; }

        [ConcurrencyCheck]
        public int CourierId { get; set; }

        public int PackageId { get; set; }

        public CourierTaskType TaskType { get; set; }

        public DateTime AssignmentTime { get; set; }
            = DateTime.UtcNow;

        public DateTime? StartedAt { get; set; }

        public int? StartedByUserId { get; set; }

        public DateTime? CompletedAt { get; set; }

        public CourierTaskResult? Result { get; set; }

        public string? FailureReason { get; set; }

        [ConcurrencyCheck]
        public CourierTaskStatus Status { get; set; }
            = CourierTaskStatus.Assigned;

        [ConcurrencyCheck]
        public bool IsLocked { get; set; }

        [ForeignKey("CourierId")]
        [InverseProperty("CourierTasks")]
        public User Courier { get; set; } = null!;

        [ForeignKey("StartedByUserId")]
        [InverseProperty("StartedCourierTasks")]
        public User? StartedByUser { get; set; }

        [ForeignKey("PackageId")]
        [InverseProperty("CourierTasks")]
        public Package Package { get; set; } = null!;
    }
}
