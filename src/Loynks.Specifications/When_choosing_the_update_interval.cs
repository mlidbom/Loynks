using Compze.Must;
using Compze.xUnitBDD;
using Xunit;

namespace Loynks.Specifications;

public class When_choosing_the_update_interval
{
   readonly SourceIndexConfig _default = new([new(@"C:\Shop")]);
   readonly SourceIndexConfig _halfMinute = new([new(@"C:\Shop")]) { UpdateInterval = TimeSpan.FromSeconds(30) };

   [XF] public void it_is_60_seconds_by_default() => _default.UpdateInterval.Must().Be(TimeSpan.FromSeconds(60));
   [XF] public void it_can_be_set_beside_the_folders() => _halfMinute.UpdateInterval.Must().Be(TimeSpan.FromSeconds(30));
   [XF] public void zero_is_valid() => (_default with { UpdateInterval = TimeSpan.Zero }).UpdateInterval.Must().Be(TimeSpan.Zero);

   [XF] public void configs_with_the_same_folders_and_interval_are_equal() =>
      (_default with { UpdateInterval = TimeSpan.FromSeconds(30) }).Must().Be(_halfMinute);

   [XF] public void equal_configs_have_the_same_hash_code() =>
      (_default with { UpdateInterval = TimeSpan.FromSeconds(30) }).GetHashCode().Must().Be(_halfMinute.GetHashCode());

   [XF] public void configs_with_different_intervals_are_not_equal() => _default.Equals(_halfMinute).Must().BeFalse();

   [XF] public void a_negative_interval_is_rejected() => RejectionOf(TimeSpan.FromMilliseconds(-1)).Must().BeExactType<ArgumentOutOfRangeException>();

   [XF] public void an_interval_longer_than_a_timer_can_wait_is_rejected() =>
      RejectionOf(TimeSpan.MaxValue).Must().BeExactType<ArgumentOutOfRangeException>();

   Exception? RejectionOf(TimeSpan interval) => Record.Exception(() => _default with { UpdateInterval = interval });
}
