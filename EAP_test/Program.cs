using System;
using EAP_test;

class Demo
{
    static void Main()
    {
        string text = @"S16F9Unknown:'s16F9'
<L[4]
    <U4[1] 2>
    <A[16] '2025071907360168'>
    <A[14] 'BTP04591-16-01'>
    <L[1]
        <L[2]
            <U4[1] 130032>
            <U1[1] 1>
        >
    >
>";

        var msg = SecsTextParser.ParseMessage(text);

        Console.WriteLine(msg);                         // S16F9 S16F9Unknown s16F9
        Console.WriteLine(msg.Root!.Describe());       // 以标准格式打印回去

        // 访问具体节点（示例）
        var root = (SecsList)msg.Root;
        var u4First = (SecsArray<uint>)root.Items[0];
        Console.WriteLine($"First U4 value: {u4First.Values[0]}");  // 2

        var a1 = (SecsAscii)root.Items[1];
        var a2 = (SecsAscii)root.Items[2];
        Console.WriteLine(a1.Value);                   // 2025071907360168
        Console.WriteLine(a2.Value);                   // BTP04591-16-01

        var innerList = (SecsList)root.Items[3];
        var innerInner = (SecsList)innerList.Items[0];
        var lotId = (SecsArray<uint>)innerInner.Items[0];
        var flag = (SecsArray<byte>)innerInner.Items[1];
        Console.WriteLine($"{lotId.Values[0]}, {flag.Values[0]}");  // 130032, 1

        EQP_ReadyToLoad eQP_ReadyToLoad = new EQP_ReadyToLoad();
        eQP_ReadyToLoad.Main();
    }
}
