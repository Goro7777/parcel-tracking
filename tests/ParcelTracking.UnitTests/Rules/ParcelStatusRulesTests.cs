using ParcelTracking.Domain.Enums;
using ParcelTracking.Domain.Rules;

namespace ParcelTracking.UnitTests.Rules;

public class ParcelStatusRulesTests
{
    [Fact]
    public void LabelCreated_CanTransition_To_PickedUp()
    {
        Assert.True(ParcelStatusRules.CanTransition(
            ParcelStatus.LabelCreated, ParcelStatus.PickedUp));
    }

    [Fact]
    public void LabelCreated_CanTransition_To_Exception()
    {
        Assert.True(ParcelStatusRules.CanTransition(
            ParcelStatus.LabelCreated, ParcelStatus.Exception));
    }

    [Fact]
    public void LabelCreated_Cannot_Skip_To_Delivered()
    {
        Assert.False(ParcelStatusRules.CanTransition(
            ParcelStatus.LabelCreated, ParcelStatus.Delivered));
    }

    [Fact]
    public void LabelCreated_Cannot_Skip_To_InTransit()
    {
        Assert.False(ParcelStatusRules.CanTransition(
            ParcelStatus.LabelCreated, ParcelStatus.InTransit));
    }

    [Fact]
    public void PickedUp_CanTransition_To_InTransit()
    {
        Assert.True(ParcelStatusRules.CanTransition(
            ParcelStatus.PickedUp, ParcelStatus.InTransit));
    }

    [Fact]
    public void InTransit_CanTransition_To_OutForDelivery()
    {
        Assert.True(ParcelStatusRules.CanTransition(
            ParcelStatus.InTransit, ParcelStatus.OutForDelivery));
    }

    [Fact]
    public void OutForDelivery_CanTransition_To_Delivered()
    {
        Assert.True(ParcelStatusRules.CanTransition(
            ParcelStatus.OutForDelivery, ParcelStatus.Delivered));
    }

    [Fact]
    public void Exception_CanTransition_To_Returned()
    {
        Assert.True(ParcelStatusRules.CanTransition(
            ParcelStatus.Exception, ParcelStatus.Returned));
    }

    [Fact]
    public void Exception_Cannot_Transition_To_Delivered()
    {
        Assert.False(ParcelStatusRules.CanTransition(
            ParcelStatus.Exception, ParcelStatus.Delivered));
    }

    [Fact]
    public void Delivered_Is_Terminal()
    {
        Assert.True(ParcelStatusRules.IsTerminal(ParcelStatus.Delivered));
    }

    [Fact]
    public void Returned_Is_Terminal()
    {
        Assert.True(ParcelStatusRules.IsTerminal(ParcelStatus.Returned));
    }

    [Fact]
    public void LabelCreated_Is_Not_Terminal()
    {
        Assert.False(ParcelStatusRules.IsTerminal(ParcelStatus.LabelCreated));
    }

    [Fact]
    public void Delivered_Cannot_Transition_To_Anything()
    {
        var allowed = ParcelStatusRules.GetAllowedTransitions(ParcelStatus.Delivered);
        Assert.Empty(allowed);
    }

    [Fact]
    public void Returned_Cannot_Transition_To_Anything()
    {
        var allowed = ParcelStatusRules.GetAllowedTransitions(ParcelStatus.Returned);
        Assert.Empty(allowed);
    }

    [Fact]
    public void Delivered_Cannot_Transition_To_InTransit()
    {
        Assert.False(ParcelStatusRules.CanTransition(
            ParcelStatus.Delivered, ParcelStatus.InTransit));
    }

    [Theory]
    [InlineData(ParcelStatus.LabelCreated)]
    [InlineData(ParcelStatus.PickedUp)]
    [InlineData(ParcelStatus.InTransit)]
    [InlineData(ParcelStatus.OutForDelivery)]
    public void Active_States_Can_Transition_To_Exception(ParcelStatus from)
    {
        Assert.True(ParcelStatusRules.CanTransition(from, ParcelStatus.Exception));
    }

    [Fact]
    public void LabelCreated_Has_Two_Allowed_Transitions()
    {
        var allowed = ParcelStatusRules.GetAllowedTransitions(ParcelStatus.LabelCreated);
        Assert.Equal(2, allowed.Count);
        Assert.Contains(ParcelStatus.PickedUp, allowed);
        Assert.Contains(ParcelStatus.Exception, allowed);
    }

    [Fact]
    public void Exception_Has_One_Allowed_Transition()
    {
        var allowed = ParcelStatusRules.GetAllowedTransitions(ParcelStatus.Exception);
        Assert.Single(allowed);
        Assert.Contains(ParcelStatus.Returned, allowed);
    }
}
