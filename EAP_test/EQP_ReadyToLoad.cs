using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EAP_test
{
    public class EQP_ReadyToLoad
    {
        public void Main()
        {
            // 新建消息
            var msg = new SecsMessage
            {
                Stream = 6,
                Function = 11,
                Label = "ReadyToLoad",
                Title = "S6F11"
            };

            // 根是一个 L[4]
            var root = new SecsList();

            // 第1个元素: <U4[1] 2001>
            var u4 = new SecsArray<uint>("U4");
            u4.Values.Add(2001);
            root.Items.Add(u4);

            // 第2个元素: <A[16] '2025071907360168'>
            var a1 = new SecsAscii { Value = "BTP39671" };
            root.Items.Add(a1);

            // 第3个元素: <B[1] '2'>
            var a2 = new SecsArray<uint>("B");
            a2.Values.Add(2);
            root.Items.Add(a2);

            // 第4个元素: <L[1] <L[2] ... >>
            var outerList = new SecsList();
            var innerList = new SecsList();

            var lotId = new SecsArray<uint>("U4");
            lotId.Values.Add(130032);
            innerList.Items.Add(lotId);

            var flag = new SecsArray<byte>("U1");
            flag.Values.Add(1);
            innerList.Items.Add(flag);

            outerList.Items.Add(innerList);
            root.Items.Add(outerList);

            msg.Root = root;

            // 打印
            Console.WriteLine(msg);
            Console.WriteLine(msg.Root!.Describe());
        }
    }
}
